using FluxoCaixa.Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace FluxoCaixa.Consolidado.Worker;

/// <summary>Registra o fechamento: saldos até a data passam a ser definitivos (RN16).</summary>
public sealed class DiaFechadoConsumer(ConsolidadoDbContext db) : IConsumer<DiaFechado>
{
    public async Task Consume(ConsumeContext<DiaFechado> context)
    {
        var data = context.Message.DataFechamento;

        // Idempotente, só avança a data
        await db.Database.ExecuteSqlAsync($"""
            UPDATE controle_fechamento
               SET data_ultimo_fechamento = {data}
             WHERE id = 1
               AND (data_ultimo_fechamento IS NULL OR data_ultimo_fechamento < {data})
            """, context.CancellationToken);
    }
}