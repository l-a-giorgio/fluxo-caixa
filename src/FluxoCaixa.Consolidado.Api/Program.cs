using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using FluxoCaixa.Consolidado.Api;
using FluxoCaixa.Consolidado.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddConsolidadoDb(config.GetConnectionString("Consolidado"));
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ConsultaSaldoService>();

// Mesmo emissor e chave da API de Lançamentos (no alvo, ambos validam tokens do Keycloak)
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
    .AddPolicy(SaldosEndpoints.PoliticaConsultar, p => p.RequireRole("Lancador", "Consolidador", "Auditor"));

// Limite acima do pico exigido (50 req/s), apenas para proteção contra abuso (RNF13)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    Microsoft.AspNetCore.RateLimiting.RateLimiterOptionsExtensions.AddFixedWindowLimiter(o, "padrao", w =>
    {
        w.PermitLimit = 500;
        w.Window = TimeSpan.FromSeconds(1);
        w.QueueLimit = 0;
    });
});

builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapHealthChecks("/health");
app.MapSaldosEndpoints();

await ConsolidadoDatabase.InicializarAsync(app.Services, app.Logger);
app.Run();