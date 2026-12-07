using FluxoCaixa.Consolidado.Infrastructure;
using FluxoCaixa.Consolidado.Worker;
using MassTransit;

var builder = Host.CreateApplicationBuilder(args);
var config = builder.Configuration;

builder.Services.AddConsolidadoDb(config.GetConnectionString("Consolidado"));

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<LancamentoRegistradoConsumer>();
    x.AddConsumer<DiaFechadoConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(config["RabbitMq:Host"] ?? "localhost", "/", h =>
        {
            h.Username(config["RabbitMq:Username"] ?? "guest");
            h.Password(config["RabbitMq:Password"] ?? "guest");
        });

        // Retentativas com backoff exponencial; esgotadas, a mensagem vai para a fila de erro (DLQ).
        cfg.UseMessageRetry(r => r.Exponential(5,
            TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(200)));

        cfg.ReceiveEndpoint("consolidado-saldos", e =>
        {
            // Processamento sequencial por instância: simplifica a ordem de aplicação dos eventos.
            e.ConcurrentMessageLimit = 1;
            e.ConfigureConsumer<LancamentoRegistradoConsumer>(context);
            e.ConfigureConsumer<DiaFechadoConsumer>(context);
        });
    });
});

var host = builder.Build();

await ConsolidadoDatabase.InicializarAsync(host.Services, host.Services.GetRequiredService<ILogger<Program>>());

host.Run();