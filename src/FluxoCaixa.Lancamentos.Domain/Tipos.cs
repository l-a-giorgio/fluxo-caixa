namespace FluxoCaixa.Lancamentos.Domain;

public enum TipoLancamento
{
    Credito = 1,
    Debito = 2
}

public enum NaturezaLancamento
{
    Normal = 1,
    Estorno = 2,
    Ajuste = 3
}

/// <summary>
/// Violação de uma regra de negócio dispara HTTP.Error 422
/// </summary>
public class RegraDeNegocioException(string mensagem) : Exception(mensagem);