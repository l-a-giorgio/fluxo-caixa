using FluxoCaixa.Consolidado.Domain;
using FluxoCaixa.Consolidado.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FluxoCaixa.Consolidado.Api;

public record SaldoDiarioResponse(
    DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal ResultadoDia,
    decimal SaldoAcumulado, string Situacao)
{
    // RN16: saldo até a data do último fechamento é definitivo, depois é provisório
    public static SaldoDiarioResponse De(SaldoDiario s, DateOnly? ultimoFechamento) => new(
        s.Data, s.TotalCreditos, s.TotalDebitos, s.ResultadoDia, s.SaldoAcumulado,
        ultimoFechamento.HasValue && s.Data <= ultimoFechamento.Value ? "Definitivo" : "Provisorio");
}

public sealed class ConsultaSaldoService(ConsolidadoDbContext db, IMemoryCache cache)
{
    // Cache
    private static readonly TimeSpan TempoCache = TimeSpan.FromSeconds(5);

    public async Task<SaldoDiarioResponse> ObterAsync(DateOnly data, CancellationToken ct)
    {
        var resposta = await cache.GetOrCreateAsync($"saldo:{data:yyyy-MM-dd}", async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TempoCache;

            var ultimoAteAData = await db.SaldosDiarios.AsNoTracking()
                .Where(s => s.Data <= data)
                .OrderByDescending(s => s.Data)
                .FirstOrDefaultAsync(ct);

            return SaldoDiarioResponse.De(SaldoDiario.ParaData(data, ultimoAteAData), await UltimoFechamentoAsync(ct));
        });

        return resposta!;
    }

    public async Task<IReadOnlyList<SaldoDiarioResponse>> ListarPeriodoAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var resposta = await cache.GetOrCreateAsync($"periodo:{de:yyyy-MM-dd}:{ate:yyyy-MM-dd}", async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TempoCache;

            var existentes = await db.SaldosDiarios.AsNoTracking()
                .Where(s => s.Data >= de && s.Data <= ate)
                .ToListAsync(ct);

            var saldoAnterior = await db.SaldosDiarios.AsNoTracking()
                .Where(s => s.Data < de)
                .OrderByDescending(s => s.Data)
                .Select(s => (decimal?)s.SaldoAcumulado)
                .FirstOrDefaultAsync(ct) ?? 0m;

            var ultimoFechamento = await UltimoFechamentoAsync(ct);

            return SaldoDiario.PreencherPeriodo(de, ate, existentes, saldoAnterior)
                .Select(s => SaldoDiarioResponse.De(s, ultimoFechamento))
                .ToList();
        });

        return resposta!;
    }

    /// <summary>RF11: lançamentos que compõem o saldo de uma data.</summary>
    public async Task<IReadOnlyList<LancamentoConsolidado>> ComposicaoAsync(DateOnly data, CancellationToken ct) =>
        await db.LancamentosConsolidados.AsNoTracking()
            .Where(l => l.DataCompetencia == data)
            .OrderBy(l => l.OcorridoEm)
            .ToListAsync(ct);

    private Task<DateOnly?> UltimoFechamentoAsync(CancellationToken ct) =>
        db.ControlesFechamento.AsNoTracking()
            .Select(c => c.DataUltimoFechamento)
            .FirstOrDefaultAsync(ct);
}