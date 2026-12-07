namespace FluxoCaixa.Consolidado.Domain;

/// <summary>Efeito de um lançamento sobre o saldo diário.</summary>
public readonly record struct MovimentoSaldo(decimal Credito, decimal Debito)
{
    /// <summary>Variação do resultado do dia e do saldo acumulado (RN12, RN13).</summary>
    public decimal Delta => Credito - Debito;

    public static MovimentoSaldo De(bool ehCredito, decimal valor)
    {
        if (valor <= 0)
            throw new ArgumentOutOfRangeException(nameof(valor), "O valor do movimento deve ser maior que zero.");

        return ehCredito ? new MovimentoSaldo(valor, 0m) : new MovimentoSaldo(0m, valor);
    }
}