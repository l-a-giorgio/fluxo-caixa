namespace FluxoCaixa.Consolidado.Domain;

/// <summary>Saldo consolidado de um dia (projeção mantida a partir dos eventos de lançamento).</summary>
public class SaldoDiario
{
    public DateOnly Data { get; private set; }
    public decimal TotalCreditos { get; private set; }
    public decimal TotalDebitos { get; private set; }
    public decimal ResultadoDia { get; private set; }
    public decimal SaldoAcumulado { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    // Exigido pelo Entity Framework.
    private SaldoDiario() { }

    public static SaldoDiario Criar(DateOnly data, decimal totalCreditos, decimal totalDebitos, decimal saldoAcumulado) => new()
    {
        Data = data,
        TotalCreditos = totalCreditos,
        TotalDebitos = totalDebitos,
        ResultadoDia = totalCreditos - totalDebitos, // RN12
        SaldoAcumulado = saldoAcumulado
    };

    /// <summary>RN15: data sem lançamentos tem resultado zero e mantém o saldo acumulado anterior.</summary>
    public static SaldoDiario SemMovimento(DateOnly data, decimal saldoAcumuladoAnterior) =>
        Criar(data, 0m, 0m, saldoAcumuladoAnterior);

    /// <summary>
    /// Saldo de uma data a partir do último saldo registrado até ela (inclusive).
    /// </summary>
    public static SaldoDiario ParaData(DateOnly data, SaldoDiario? ultimoAteAData)
    {
        if (ultimoAteAData is null)
            return SemMovimento(data, 0m);

        return ultimoAteAData.Data == data
            ? ultimoAteAData
            : SemMovimento(data, ultimoAteAData.SaldoAcumulado);
    }

    /// <summary>Monta o saldo de cada dia do período, preenchendo os dias sem movimento.</summary>
    public static IReadOnlyList<SaldoDiario> PreencherPeriodo(
        DateOnly de, DateOnly ate, IEnumerable<SaldoDiario> existentes, decimal saldoAcumuladoAnterior)
    {
        var porData = existentes.ToDictionary(s => s.Data);
        var resultado = new List<SaldoDiario>();
        var acumulado = saldoAcumuladoAnterior;

        for (var dia = de; dia <= ate; dia = dia.AddDays(1))
        {
            if (porData.TryGetValue(dia, out var saldo))
            {
                resultado.Add(saldo);
                acumulado = saldo.SaldoAcumulado;
            }
            else
            {
                resultado.Add(SemMovimento(dia, acumulado));
            }
        }

        return resultado;
    }
}