using FluxoCaixa.Consolidado.Domain;

namespace FluxoCaixa.Consolidado.Tests;

public class SaldoDiarioTests
{
    private static readonly DateOnly Dia1 = new(2026, 12, 1);

    [Fact]
    public void Movimento_de_credito_tem_delta_positivo()
    {
        var movimento = MovimentoSaldo.De(ehCredito: true, 100m);

        Assert.Equal(100m, movimento.Credito);
        Assert.Equal(0m, movimento.Debito);
        Assert.Equal(100m, movimento.Delta);
    }

    [Fact]
    public void Movimento_de_debito_tem_delta_negativo()
    {
        var movimento = MovimentoSaldo.De(ehCredito: false, 40m);

        Assert.Equal(0m, movimento.Credito);
        Assert.Equal(40m, movimento.Debito);
        Assert.Equal(-40m, movimento.Delta);
    }

    [Fact]
    public void Movimento_com_valor_invalido_falha()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MovimentoSaldo.De(true, 0m));
    }

    [Fact]
    public void Criar_calcula_o_resultado_do_dia()
    {
        var saldo = SaldoDiario.Criar(Dia1, totalCreditos: 500m, totalDebitos: 120m, saldoAcumulado: 1380m);

        Assert.Equal(380m, saldo.ResultadoDia);
    }

    [Fact]
    public void Data_sem_registro_anterior_tem_saldo_zero()
    {
        var saldo = SaldoDiario.ParaData(Dia1, ultimoAteAData: null);

        Assert.Equal(0m, saldo.ResultadoDia);
        Assert.Equal(0m, saldo.SaldoAcumulado);
    }

    [Fact]
    public void Data_sem_movimento_mantem_o_saldo_acumulado_anterior()
    {
        var anterior = SaldoDiario.Criar(Dia1, 300m, 100m, 200m);

        var saldo = SaldoDiario.ParaData(Dia1.AddDays(3), anterior);

        Assert.Equal(Dia1.AddDays(3), saldo.Data);
        Assert.Equal(0m, saldo.ResultadoDia);
        Assert.Equal(200m, saldo.SaldoAcumulado);
    }

    [Fact]
    public void Data_com_movimento_retorna_o_proprio_saldo()
    {
        var registro = SaldoDiario.Criar(Dia1, 300m, 100m, 200m);

        var saldo = SaldoDiario.ParaData(Dia1, registro);

        Assert.Same(registro, saldo);
    }

    [Fact]
    public void Periodo_preenche_dias_sem_movimento_com_o_acumulado_anterior()
    {
        var existentes = new[]
        {
            SaldoDiario.Criar(Dia1, 100m, 0m, 1100m),
            SaldoDiario.Criar(Dia1.AddDays(2), 0m, 50m, 1050m)
        };

        var periodo = SaldoDiario.PreencherPeriodo(Dia1, Dia1.AddDays(3), existentes, saldoAcumuladoAnterior: 1000m);

        Assert.Equal(4, periodo.Count);
        Assert.Equal(1100m, periodo[0].SaldoAcumulado);
        Assert.Equal(0m, periodo[1].ResultadoDia);       // dia 2: sem movimento
        Assert.Equal(1100m, periodo[1].SaldoAcumulado);  // mantém o acumulado do dia 1
        Assert.Equal(1050m, periodo[2].SaldoAcumulado);
        Assert.Equal(1050m, periodo[3].SaldoAcumulado);  // dia 4: sem movimento
    }
}