using FluxoCaixa.Lancamentos.Domain;

namespace FluxoCaixa.Lancamentos.Tests;

public class ControleFechamentoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 7);
    private static readonly DateTimeOffset Agora = new(2026, 12, 7, 18, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Sem_fechamento_nenhuma_data_esta_fechada()
    {
        var controle = new ControleFechamento();

        Assert.False(controle.ValidarFechamento(Hoje.AddDays(-30)));
    }

    [Fact]
    public void Fechamento_e_cumulativo()
    {
        var controle = new ControleFechamento();

        controle.RealizarFechamento(Hoje.AddDays(-1), "consolidador", Hoje, Agora);

        Assert.True(controle.ValidarFechamento(Hoje.AddDays(-1)));
        Assert.True(controle.ValidarFechamento(Hoje.AddDays(-10)));
        Assert.False(controle.ValidarFechamento(Hoje));
        Assert.Equal("consolidador", controle.FechadoPor);
    }

    [Fact]
    public void Fechar_a_data_corrente_falha()
    {
        var controle = new ControleFechamento();

        Assert.Throws<RegraDeNegocioException>(() =>
            controle.RealizarFechamento(Hoje, "consolidador", Hoje, Agora));
    }

    [Fact]
    public void Fechar_data_ja_fechada_falha()
    {
        var controle = new ControleFechamento();
        controle.RealizarFechamento(Hoje.AddDays(-1), "consolidador", Hoje, Agora);

        Assert.Throws<RegraDeNegocioException>(() =>
            controle.RealizarFechamento(Hoje.AddDays(-3), "consolidador", Hoje, Agora));
    }
}