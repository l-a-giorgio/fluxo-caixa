namespace FluxoCaixa.Contracts;

public enum TipoMovimento
{
    Credito = 1,
    Debito = 2
}

/// <summary>
/// Todo lançamento "Normal", "Estorno" ou "Ajuste".
/// </summary>
public record LancamentoRegistrado(
    Guid LancamentoId,
    TipoMovimento Tipo,
    decimal Valor,
    DateOnly DataCompetencia,
    string Descricao,
    string Natureza,
    Guid? LancamentoReferenciaId,
    DateTimeOffset OcorridoEm);

/// <summary>Lançamentos cumulativos, quando o caixa é fechado até uma data</summary>
public record DiaFechado(
    DateOnly DataFechamento,
    string FechadoPor,
    DateTimeOffset OcorridoEm);