using FluxoCaixa.Lancamentos.Domain;

namespace FluxoCaixa.Lancamentos.Api.Aplicacao;

public record RegistrarLancamentoRequest(TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string Descricao);

public record AjusteRequest(TipoLancamento Tipo, decimal Valor, string Justificativa);

public record FechamentoRequest(DateOnly Data);

public record LancamentoResponse(
    Guid Id, TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string Descricao,
    NaturezaLancamento Natureza, Guid? LancamentoReferenciaId, string Usuario, DateTimeOffset CriadoEm)
{
    public static LancamentoResponse De(Lancamento l) => new(
        l.Id, l.Tipo, l.Valor, l.DataCompetencia, l.Descricao,
        l.Natureza, l.LancamentoReferenciaId, l.Usuario, l.CriadoEm);
}

public record FechamentoResponse(DateOnly? DataUltimoFechamento, string? FechadoPor, DateTimeOffset? FechadoEm)
{
    public static FechamentoResponse De(ControleFechamento c) => new(c.DataUltimoFechamento, c.FechadoPor, c.FechadoEm);
}

public record Pagina<T>(IReadOnlyList<T> Itens, int NumeroPagina, int TamanhoPagina, int Total);

public static class Perfis
{
    public const string Lancador = "Lancador";
    public const string Consolidador = "Consolidador";
    public const string Auditor = "Auditor";
    public const string Administrador = "Administrador";

    public static readonly string[] Todos = [Lancador, Consolidador, Auditor, Administrador];
}

/// <summary>Políticas de acesso conforme a matriz de permissões (documento 01, seção 4.2).</summary>
public static class Politicas
{
    public const string Registrar = nameof(Registrar);
    public const string Estornar = nameof(Estornar);
    public const string Ajustar = nameof(Ajustar);
    public const string Fechar = nameof(Fechar);
    public const string Consultar = nameof(Consultar);
}