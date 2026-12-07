using FluxoCaixa.Consolidado.Domain;
using FluxoCaixa.Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace FluxoCaixa.Consolidado.Worker;

/// <summary>
/// Atualiza a projeção de saldos a cada lançamento (RF08).
/// Idempotente: um evento repetido não altera o saldo (RNF09).
/// </summary>
public sealed class LancamentoRegistradoConsumer(
    ConsolidadoDbContext db, ILogger<LancamentoRegistradoConsumer> logger) : IConsumer<LancamentoRegistrado>
{
    public async Task Consume(ConsumeContext<LancamentoRegistrado> context)
    {
        var m = context.Message;
        var ct = context.CancellationToken;
        var movimento = MovimentoSaldo.De(m.Tipo == TipoMovimento.Credito, m.Valor);
        var tipo = m.Tipo.ToString();
        var agora = DateTimeOffset.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1. Idempotência: o LancamentoId é a chave primária (se existir, o evento já foi criado)
        var inseridos = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO lancamento_consolidado
                (lancamento_id, data_competencia, tipo, valor, descricao, natureza, lancamento_referencia_id, ocorrido_em)
            VALUES
                ({m.LancamentoId}, {m.DataCompetencia}, {tipo}, {m.Valor}, {m.Descricao}, {m.Natureza}, {m.LancamentoReferenciaId}, {m.OcorridoEm})
            ON CONFLICT (lancamento_id) DO NOTHING
            """, ct);

        if (inseridos == 0)
        {
            logger.LogInformation("Lançamento {LancamentoId} já consolidado. Evento ignorado.", m.LancamentoId);
            return;
        }

        // 2. Garante a linha da data, partindo do saldo acumulado do dia anterior mais próximo (RN13, RN15).
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO saldo_diario (data, total_creditos, total_debitos, resultado_dia, saldo_acumulado, atualizado_em)
            SELECT {m.DataCompetencia}, 0, 0, 0,
                   COALESCE((SELECT s.saldo_acumulado FROM saldo_diario s
                             WHERE s.data < {m.DataCompetencia}
                             ORDER BY s.data DESC LIMIT 1), 0),
                   {agora}
            ON CONFLICT (data) DO NOTHING
            """, ct);

        // 3. Aplica o movimento nos totais e no resultado do dia (RN12).
        await db.Database.ExecuteSqlAsync($"""
            UPDATE saldo_diario
               SET total_creditos = total_creditos + {movimento.Credito},
                   total_debitos  = total_debitos  + {movimento.Debito},
                   resultado_dia  = resultado_dia  + {movimento.Delta},
                   atualizado_em  = {agora}
             WHERE data = {m.DataCompetencia}
            """, ct);

        // 4. Propaga a variação ao saldo acumulado da data e das datas seguintes (RN13).
        //    Dias fechados não recebem lançamentos (RN05), então só datas abertas são afetadas.
        await db.Database.ExecuteSqlAsync($"""
            UPDATE saldo_diario
               SET saldo_acumulado = saldo_acumulado + {movimento.Delta}
             WHERE data >= {m.DataCompetencia}
            """, ct);

        await tx.CommitAsync(ct);

        logger.LogInformation("Lançamento {LancamentoId} consolidado em {Data}.", m.LancamentoId, m.DataCompetencia);
    }
}