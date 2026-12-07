using FluxoCaixa.Lancamentos.Domain;

namespace FluxoCaixa.Lancamentos.Tests;

public class LancamentoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 7);
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(-3));

    private static ControleFechamento ControleSemFechamento() => new();

    private static ControleFechamento ControleFechadoAte(DateOnly data)
    {
        var controle = new ControleFechamento();
        controle.RealizarFechamento(data, "consolidador", Hoje, Agora);
        return controle;
    }

    private static Lancamento CreditoValido(DateOnly? data = null, ControleFechamento? controle = null) =>
        Lancamento.Registrar(TipoLancamento.Credito, 100.50m, data ?? Hoje, "Venda balcão",
            "lancador", controle ?? ControleSemFechamento(), Hoje, Agora);

    [Fact]
    public void Registrar_credito_valido_cria_lancamento_normal()
    {
        var lancamento = CreditoValido();

        Assert.NotEqual(Guid.Empty, lancamento.Id);
        Assert.Equal(TipoLancamento.Credito, lancamento.Tipo);
        Assert.Equal(100.50m, lancamento.Valor);
        Assert.Equal(NaturezaLancamento.Normal, lancamento.Natureza);
        Assert.Null(lancamento.LancamentoReferenciaId);
        Assert.Equal("lancador", lancamento.Usuario);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10.5)]
    public void Registrar_com_valor_menor_ou_igual_a_zero_falha(double valor)
    {
        Assert.Throws<RegraDeNegocioException>(() =>
            Lancamento.Registrar(TipoLancamento.Debito, (decimal)valor, Hoje, "Fornecedor",
                "lancador", ControleSemFechamento(), Hoje, Agora));
    }

    [Fact]
    public void Registrar_com_mais_de_duas_casas_decimais_falha()
    {
        Assert.Throws<RegraDeNegocioException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 10.123m, Hoje, "Venda",
                "lancador", ControleSemFechamento(), Hoje, Agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Registrar_sem_descricao_falha(string descricao)
    {
        Assert.Throws<RegraDeNegocioException>(() =>
            Lancamento.Registrar(TipoLancamento.Credito, 10m, Hoje, descricao,
                "lancador", ControleSemFechamento(), Hoje, Agora));
    }

    [Fact]
    public void Registrar_com_data_futura_falha()
    {
        Assert.Throws<RegraDeNegocioException>(() => CreditoValido(data: Hoje.AddDays(1)));
    }

    [Fact]
    public void Registrar_em_dia_fechado_falha()
    {
        var controle = ControleFechadoAte(Hoje.AddDays(-2));

        Assert.Throws<RegraDeNegocioException>(() =>
            CreditoValido(data: Hoje.AddDays(-3), controle: controle));
    }

    [Fact]
    public void Registrar_retroativo_em_dia_aberto_e_permitido()
    {
        var controle = ControleFechadoAte(Hoje.AddDays(-5));

        var lancamento = CreditoValido(data: Hoje.AddDays(-2), controle: controle);

        Assert.Equal(Hoje.AddDays(-2), lancamento.DataCompetencia);
    }

    [Fact]
    public void Estornar_gera_lancamento_inverso_na_mesma_data_e_vinculado()
    {
        var original = CreditoValido(data: Hoje.AddDays(-1));

        var estorno = original.Estornar("lancador", ControleSemFechamento(), Agora);

        Assert.Equal(TipoLancamento.Debito, estorno.Tipo);
        Assert.Equal(original.Valor, estorno.Valor);
        Assert.Equal(original.DataCompetencia, estorno.DataCompetencia);
        Assert.Equal(NaturezaLancamento.Estorno, estorno.Natureza);
        Assert.Equal(original.Id, estorno.LancamentoReferenciaId);
    }

    [Fact]
    public void Estornar_um_estorno_falha()
    {
        var estorno = CreditoValido().Estornar("lancador", ControleSemFechamento(), Agora);

        Assert.Throws<RegraDeNegocioException>(() =>
            estorno.Estornar("lancador", ControleSemFechamento(), Agora));
    }

    [Fact]
    public void Estornar_lancamento_de_dia_fechado_falha()
    {
        var original = CreditoValido(data: Hoje.AddDays(-3));
        var controle = ControleFechadoAte(Hoje.AddDays(-1));

        Assert.Throws<RegraDeNegocioException>(() => original.Estornar("lancador", controle, Agora));
    }

    [Fact]
    public void Ajustar_lancamento_de_dia_fechado_cria_ajuste_na_data_corrente()
    {
        var original = CreditoValido(data: Hoje.AddDays(-3));
        var controle = ControleFechadoAte(Hoje.AddDays(-1));

        var ajuste = original.Ajustar(TipoLancamento.Debito, 100.50m, "Venda lançada em duplicidade",
            "consolidador", controle, Hoje, Agora);

        Assert.Equal(Hoje, ajuste.DataCompetencia);
        Assert.Equal(NaturezaLancamento.Ajuste, ajuste.Natureza);
        Assert.Equal(original.Id, ajuste.LancamentoReferenciaId);
    }

    [Fact]
    public void Ajustar_lancamento_de_dia_aberto_falha()
    {
        var original = CreditoValido();

        Assert.Throws<RegraDeNegocioException>(() =>
            original.Ajustar(TipoLancamento.Debito, 10m, "Correção", "consolidador",
                ControleSemFechamento(), Hoje, Agora));
    }
}