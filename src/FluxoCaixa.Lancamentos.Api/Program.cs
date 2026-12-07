using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Endpoints;
using FluxoCaixa.Lancamentos.Api.Infrastructure;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Banco de dados
builder.Services.AddDbContext<LancamentosDbContext>(o =>
    o.UseNpgsql(config.GetConnectionString("Lancamentos")));

// Mensageria 
builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<LancamentosDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox(); // grava no outbox e um serviço em segundo plano entrega ao broker (rabbit)
        o.QueryDelay = TimeSpan.FromSeconds(1);
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(config["RabbitMq:Host"] ?? "localhost", "/", h =>
        {
            h.Username(config["RabbitMq:Username"] ?? "guest");
            h.Password(config["RabbitMq:Password"] ?? "guest");
        });
        cfg.ConfigureEndpoints(context);
    });
});

// Autenticação JWT e autorização por perfil
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = config["Auth:Issuer"],
            ValidAudience = config["Auth:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Auth:SigningKey"]!)),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Politicas.Registrar, p => p.RequireRole(Perfis.Lancador))
    .AddPolicy(Politicas.Estornar, p => p.RequireRole(Perfis.Lancador, Perfis.Consolidador))
    .AddPolicy(Politicas.Ajustar, p => p.RequireRole(Perfis.Consolidador))
    .AddPolicy(Politicas.Fechar, p => p.RequireRole(Perfis.Consolidador))
    .AddPolicy(Politicas.Consultar, p => p.RequireRole(Perfis.Lancador, Perfis.Consolidador, Perfis.Auditor));

// Proteção contra abuso (RNF13)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddFixedWindowLimiter("padrao", w =>
    {
        w.PermitLimit = 200;
        w.Window = TimeSpan.FromSeconds(1);
        w.QueueLimit = 0;
    });
});

// Enums como texto no JSON ("Credito" em vez de 1)
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddExceptionHandler<ExcecaoHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FusoHorario>();
builder.Services.AddScoped<LancamentoService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapDevTokenEndpoints(config);
}

app.MapHealthChecks("/health");
app.MapLancamentosEndpoints();

await InicializarBancoAsync(app);
app.Run();

// MVP: cria o esquema na inicialização. ver migrations para prod.
static async Task InicializarBancoAsync(WebApplication app)
{
    for (var tentativa = 1; ; tentativa++)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LancamentosDbContext>();
            await db.Database.EnsureCreatedAsync();
            return;
        }
        catch (Exception ex) when (tentativa < 10)
        {
            app.Logger.LogWarning(ex, "Banco indisponível (tentativa {Tentativa}). Nova tentativa em 3s.", tentativa);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}