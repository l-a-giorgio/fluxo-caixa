using FluxoCaixa.Contracts;
using FluxoCaixa.Lancamentos.Api.Infrastructure;
using FluxoCaixa.Lancamentos.Domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace FluxoCaixa.Lancamentos.Api.Aplicacao;

public sealed class LancamentoService(LancamentosDbContext db, IPublishEndpoint publish, FusoHorario fuso)
{
    private const int TamanhoMaximoPagina = 100;

    public async Task<(Lancamento Lancamento, bool Criado)> RegistrarAsync(
        RegistrarLancamentoRequest req, string usuario, string? idempotencyKey, CancellationToken ct)
    {
        // RN17: requisição repetida com a mesma chave devolve o lançamento já existente.
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existente = await BuscarPorChaveAsync(idempotencyKey, ct);
            if (existente is not null)
                return (existente, false);
        }

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var controle = await ObterControleAsync(bloqueioExclusivo: false, ct);

            var lancamento = Lancamento.Registrar(
                req.Tipo, req.Valor, req.DataCompetencia, req.Descricao, usuario,
                controle, fuso.Hoje, fuso.AgoraUtc, idempotencyKey);

            db.Lancamentos.Add(lancamento);
            await publish.Publish(ParaEvento(lancamento), ct); // grava no outbox, não no broker
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return (lancamento, true);
        }
        catch (DbUpdateException) when (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            // Duas requisições simultâneas com a mesma chave
            db.ChangeTracker.Clear();
            var existente = await BuscarPorChaveAsync(idempotencyKey, ct);
            if (existente is not null)
                return (existente, false);
            throw;
        }
    }

    public async Task<Lancamento?> EstornarAsync(Guid id, string usuario, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var controle = await ObterControleAsync(bloqueioExclusivo: false, ct);

        var original = await db.Lancamentos.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (original is null)
            return null;

        var jaEstornado = await db.Lancamentos.AnyAsync(
            l => l.LancamentoReferenciaId == id && l.Natureza == NaturezaLancamento.Estorno, ct);
        if (jaEstornado)
            throw new RegraDeNegocioException("Este lançamento já foi estornado.");

        var estorno = original.Estornar(usuario, controle, fuso.AgoraUtc);

        db.Lancamentos.Add(estorno);
        await publish.Publish(ParaEvento(estorno), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return estorno;
    }

    public async Task<Lancamento?> AjustarAsync(Guid id, AjusteRequest req, string usuario, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var controle = await ObterControleAsync(bloqueioExclusivo: false, ct);

        var original = await db.Lancamentos.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (original is null)
            return null;

        var ajuste = original.Ajustar(req.Tipo, req.Valor, req.Justificativa, usuario,
            controle, fuso.Hoje, fuso.AgoraUtc);

        db.Lancamentos.Add(ajuste);
        await publish.Publish(ParaEvento(ajuste), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ajuste;
    }

    public async Task<ControleFechamento> FecharAsync(DateOnly data, string usuario, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Bloqueio exclusivo: aguarda lançamentos em andamento e impede novos até o commit.
        var controle = await ObterControleAsync(bloqueioExclusivo: true, ct);

        controle.RealizarFechamento(data, usuario, fuso.Hoje, fuso.AgoraUtc);

        await publish.Publish(new DiaFechado(data, usuario, fuso.AgoraUtc), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return controle;
    }

    public async Task<ControleFechamento> ObterSituacaoAsync(CancellationToken ct) =>
        await db.ControlesFechamento.AsNoTracking().SingleAsync(ct);

    public async Task<Lancamento?> ObterAsync(Guid id, CancellationToken ct) =>
        await db.Lancamentos.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<Pagina<LancamentoResponse>> ListarAsync(
        DateOnly de, DateOnly ate, int pagina, int tamanho, CancellationToken ct)
    {
        if (de > ate)
            throw new RegraDeNegocioException("A data inicial deve ser menor ou igual à data final.");

        pagina = Math.Max(pagina, 1);
        tamanho = Math.Clamp(tamanho, 1, TamanhoMaximoPagina);

        var consulta = db.Lancamentos.AsNoTracking()
            .Where(l => l.DataCompetencia >= de && l.DataCompetencia <= ate);

        var total = await consulta.CountAsync(ct);
        var itens = await consulta
            .OrderBy(l => l.DataCompetencia).ThenBy(l => l.CriadoEm)
            .Skip((pagina - 1) * tamanho).Take(tamanho)
            .ToListAsync(ct);

        return new Pagina<LancamentoResponse>(itens.Select(LancamentoResponse.De).ToList(), pagina, tamanho, total);
    }

    private Task<Lancamento?> BuscarPorChaveAsync(string chave, CancellationToken ct) =>
        db.Lancamentos.AsNoTracking().FirstOrDefaultAsync(l => l.IdempotencyKey == chave, ct);

    private async Task<ControleFechamento> ObterControleAsync(bool bloqueioExclusivo, CancellationToken ct)
    {
        // FOR SHARE: vários lançamentos simultâneos. FOR UPDATE: exclusivo, usado no fechamento.
        var sql = bloqueioExclusivo
            ? "SELECT * FROM controle_fechamento WHERE \"Id\" = 1 FOR UPDATE"
            : "SELECT * FROM controle_fechamento WHERE \"Id\" = 1 FOR SHARE";

        var resultado = await db.ControlesFechamento.FromSqlRaw(sql).ToListAsync(ct);
        return resultado.Single();
    }

    private static LancamentoRegistrado ParaEvento(Lancamento l) => new(
        l.Id,
        l.Tipo == TipoLancamento.Credito ? TipoMovimento.Credito : TipoMovimento.Debito,
        l.Valor,
        l.DataCompetencia,
        l.Descricao,
        l.Natureza.ToString(),
        l.LancamentoReferenciaId,
        l.CriadoEm);
}