namespace FluxoCaixa.Lancamentos.Api.Infrastructure;

/// <summary>
/// Fonte única de data e hora do negócio.
/// </summary>
public sealed class FusoHorario(TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo Fuso = ObterFuso();

    public DateTimeOffset AgoraUtc => timeProvider.GetUtcNow();

    public DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(AgoraUtc, Fuso).DateTime);

    private static TimeZoneInfo ObterFuso()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            // Ambientes sem base de fusos: Brasília não tem horário de verão desde 2019.
            return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT");
        }
    }
}