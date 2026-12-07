namespace FluxoCaixa.Consolidado.Api;

public static class SaldosEndpoints
{
    public const string PoliticaConsultar = "Consultar";

    public static void MapSaldosEndpoints(this IEndpointRouteBuilder app)
    {
        var saldos = app.MapGroup("/api/saldos")
            .RequireAuthorization(PoliticaConsultar)
            .RequireRateLimiting("padrao")
            .WithTags("Saldos");

        // RF09: saldo de uma data
        saldos.MapGet("/{data}", async (DateOnly data, ConsultaSaldoService service, CancellationToken ct) =>
            Results.Ok(await service.ObterAsync(data, ct)));

        // RF10: saldo por período (até 31 dias)
        saldos.MapGet("/", async (DateOnly de, DateOnly ate, ConsultaSaldoService service, CancellationToken ct) =>
        {
            if (de > ate || ate.DayNumber - de.DayNumber > 30)
                return Results.BadRequest("Informe um período de até 31 dias, com a data inicial menor ou igual à final.");

            return Results.Ok(await service.ListarPeriodoAsync(de, ate, ct));
        });

        // RF11: composição do saldo de uma data
        saldos.MapGet("/{data}/composicao", async (DateOnly data, ConsultaSaldoService service, CancellationToken ct) =>
            Results.Ok(await service.ComposicaoAsync(data, ct)));
    }
}