namespace FluxoCaixa.Lancamentos.Domain;

/// <summary>
/// Controle do fechamento do caixa, registro único
/// Fechamento cumulativo (conforme RN10), situação derivada da data do último fechamento.
/// </summary>
public class ControleFechamento
{
    public const int IdUnico = 1;

    public int Id { get; private set; } = IdUnico;
    public DateOnly? DataUltimoFechamento { get; private set; }
    public string? FechadoPor { get; private set; } //Pode ser substituido por ID_USUÁRIO no futuro
    public DateTimeOffset? FechadoEm { get; private set; }

    public bool ValidarFechamento(DateOnly? data)
    {
        return DataUltimoFechamento.HasValue && data <= DataUltimoFechamento.Value;
    }

    /// <summary>
    /// Faz o fechamento da data informada e todas as anteriores ainda abertas (conforme RN10).
    /// </summary>
    public void RealizarFechamento(DateOnly data, string usuario, DateOnly hoje, DateTimeOffset agora)
    {
    
        //garantir que todos os registros que serão marcados como processados tenham exatamente a mesma data e hora de modificação - Verificar
        
        if (string.IsNullOrWhiteSpace(usuario))
            throw new RegraDeNegocioException("O usuário responsável pelo fechamento é obrigatório.");

        // RN09: a data corrente fica sempre aberta para receber ajustes.
        if (data >= hoje)
            throw new RegraDeNegocioException("Só é possível fechar datas anteriores à data corrente.");

        // RN11: data fechada não é reaberta nem fechada novamente.
        if (ValidarFechamento(data))
            throw new RegraDeNegocioException($"A data {data:dd/MM/yyyy} já está fechada.");

        DataUltimoFechamento = data;
        FechadoPor = usuario;
        FechadoEm = agora;
    }
}