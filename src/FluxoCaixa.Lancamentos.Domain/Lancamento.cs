namespace FluxoCaixa.Lancamentos.Domain;

/// <summary>
/// Registro imutável de uma movimentação do caixa (RN04).
/// Correções são feitas por novos lançamentos: estorno (dia aberto) ou ajuste (dia fechado).
/// </summary>
public class Lancamento
{
    public const int TamanhoMaximoDescricao = 200;

    public Guid Id { get; private set; }
    public TipoLancamento Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly DataCompetencia { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public NaturezaLancamento Natureza { get; private set; }
    public Guid? LancamentoReferenciaId { get; private set; }
    public string Usuario { get; private set; } = string.Empty;
    public DateTimeOffset CriadoEm { get; private set; }
    public string? IdempotencyKey { get; private set; }

    // Exigido pelo Entity Framework.
    private Lancamento() { }

    private Lancamento(
        TipoLancamento tipo, decimal valor, DateOnly dataCompetencia, string descricao,
        NaturezaLancamento natureza, Guid? lancamentoReferenciaId, string usuario,
        DateTimeOffset agora, string? idempotencyKey)
    {
        Id = Guid.CreateVersion7(); // GUID ordenável no tempo: melhor para índices
        Tipo = tipo;
        Valor = valor;
        DataCompetencia = dataCompetencia;
        Descricao = descricao;
        Natureza = natureza;
        LancamentoReferenciaId = lancamentoReferenciaId;
        Usuario = usuario;
        CriadoEm = agora;
        IdempotencyKey = idempotencyKey;
    }

    /// <summary>RF01 — Registrar lançamento de crédito ou débito.</summary>
    public static Lancamento Registrar(
        TipoLancamento tipo, decimal valor, DateOnly dataCompetencia, string descricao,
        string usuario, ControleFechamento controle, DateOnly hoje, DateTimeOffset agora,
        string? idempotencyKey = null)
    {
        Validar(tipo, valor, descricao, usuario);

        // RN03
        if (dataCompetencia > hoje)
            throw new RegraDeNegocioException("A data de competência não pode ser futura.");

        // RN05
        if (controle.ValidarFechamento(dataCompetencia))
            throw new RegraDeNegocioException(
                $"A data {dataCompetencia:dd/MM/yyyy} está fechada. Utilize um ajuste para corrigir dias fechados.");

        return new Lancamento(tipo, valor, dataCompetencia, descricao.Trim(),
            NaturezaLancamento.Normal, null, usuario, agora, idempotencyKey);
    }

    /// <summary>RF02 — Estornar: lançamento de sinal contrário, na mesma data de competência.</summary>
    public Lancamento Estornar(string usuario, ControleFechamento controle, DateTimeOffset agora)
    {
        if (string.IsNullOrWhiteSpace(usuario))
            throw new RegraDeNegocioException("O usuário é obrigatório.");

        // RN07 (parte 1). A parte 2 — estornar apenas uma vez — é garantida
        // pelo serviço de aplicação e por um índice único no banco.
        if (Natureza == NaturezaLancamento.Estorno)
            throw new RegraDeNegocioException("Um estorno não pode ser estornado.");

        // RN06
        if (controle.ValidarFechamento(DataCompetencia))
            throw new RegraDeNegocioException(
                "O lançamento pertence a um dia fechado e não pode ser estornado. Utilize um ajuste.");

        var tipoInverso = Tipo == TipoLancamento.Credito ? TipoLancamento.Debito : TipoLancamento.Credito;

        return new Lancamento(tipoInverso, Valor, DataCompetencia, Formatar($"Estorno: {Descricao}"),
            NaturezaLancamento.Estorno, Id, usuario, agora, null);
    }

    /// <summary>RF03 — Ajuste: corrige, na data corrente, um lançamento de dia fechado (RN08).</summary>
    public Lancamento Ajustar(
        TipoLancamento tipo, decimal valor, string justificativa, string usuario,
        ControleFechamento controle, DateOnly hoje, DateTimeOffset agora)
    {
        if (!controle.ValidarFechamento(DataCompetencia))
            throw new RegraDeNegocioException(
                "O lançamento pertence a um dia aberto. Utilize o estorno.");

        Validar(tipo, valor, justificativa, usuario);

        if (controle.ValidarFechamento(hoje))
            throw new RegraDeNegocioException("A data corrente está fechada.");

        return new Lancamento(tipo, valor, hoje, justificativa.Trim(),
            NaturezaLancamento.Ajuste, Id, usuario, agora, null);
    }

    // RN01 e RN02
    private static void Validar(TipoLancamento tipo, decimal valor, string descricao, string usuario)
    {
        if (!Enum.IsDefined(tipo))
            throw new RegraDeNegocioException("Tipo de lançamento inválido.");

        if (valor <= 0)
            throw new RegraDeNegocioException("O valor deve ser maior que zero.");

        if (decimal.Round(valor, 2) != valor)
            throw new RegraDeNegocioException("O valor deve ter no máximo 2 casas decimais.");

        if (string.IsNullOrWhiteSpace(descricao))
            throw new RegraDeNegocioException("A descrição é obrigatória.");

        if (descricao.Trim().Length > TamanhoMaximoDescricao)
            throw new RegraDeNegocioException(
                $"A descrição deve ter no máximo {TamanhoMaximoDescricao} caracteres.");

        if (string.IsNullOrWhiteSpace(usuario))
            throw new RegraDeNegocioException("O usuário é obrigatório.");
    }

    private static string Formatar(string texto) =>
        texto.Length <= TamanhoMaximoDescricao ? texto : texto[..TamanhoMaximoDescricao];
}