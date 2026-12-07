using FluxoCaixa.Consolidado.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FluxoCaixa.Consolidado.Infrastructure;

/// <summary>Cópia dos lançamentos recebidos, usada para a composição do saldo (RF11) e para a idempotência.</summary>
public class LancamentoConsolidado
{
    public Guid LancamentoId { get; set; }
    public DateOnly DataCompetencia { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string Natureza { get; set; } = string.Empty;
    public Guid? LancamentoReferenciaId { get; set; }
    public DateTimeOffset OcorridoEm { get; set; }
}

/// <summary>Data do último fechamento, recebida pelo evento DiaFechado.</summary>
public class ControleFechamentoConsolidado
{
    public int Id { get; set; }
    public DateOnly? DataUltimoFechamento { get; set; }
}

public class ConsolidadoDbContext(DbContextOptions<ConsolidadoDbContext> options) : DbContext(options)
{
    public DbSet<SaldoDiario> SaldosDiarios => Set<SaldoDiario>();
    public DbSet<LancamentoConsolidado> LancamentosConsolidados => Set<LancamentoConsolidado>();
    public DbSet<ControleFechamentoConsolidado> ControlesFechamento => Set<ControleFechamentoConsolidado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SaldoDiario>(e =>
        {
            e.ToTable("saldo_diario");
            e.HasKey(x => x.Data);
            e.Property(x => x.Data).HasColumnName("data");
            e.Property(x => x.TotalCreditos).HasColumnName("total_creditos").HasPrecision(18, 2);
            e.Property(x => x.TotalDebitos).HasColumnName("total_debitos").HasPrecision(18, 2);
            e.Property(x => x.ResultadoDia).HasColumnName("resultado_dia").HasPrecision(18, 2);
            e.Property(x => x.SaldoAcumulado).HasColumnName("saldo_acumulado").HasPrecision(18, 2);
            e.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em");
        });

        modelBuilder.Entity<LancamentoConsolidado>(e =>
        {
            e.ToTable("lancamento_consolidado");
            e.HasKey(x => x.LancamentoId);
            e.Property(x => x.LancamentoId).HasColumnName("lancamento_id");
            e.Property(x => x.DataCompetencia).HasColumnName("data_competencia");
            e.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(10);
            e.Property(x => x.Valor).HasColumnName("valor").HasPrecision(18, 2);
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(200);
            e.Property(x => x.Natureza).HasColumnName("natureza").HasMaxLength(10);
            e.Property(x => x.LancamentoReferenciaId).HasColumnName("lancamento_referencia_id");
            e.Property(x => x.OcorridoEm).HasColumnName("ocorrido_em");
            e.HasIndex(x => x.DataCompetencia);
        });

        modelBuilder.Entity<ControleFechamentoConsolidado>(e =>
        {
            e.ToTable("controle_fechamento");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.DataUltimoFechamento).HasColumnName("data_ultimo_fechamento");
            e.HasData(new ControleFechamentoConsolidado { Id = 1 });
        });
    }
}

public static class ConsolidadoDatabase
{
    public static IServiceCollection AddConsolidadoDb(this IServiceCollection services, string? connectionString) =>
        services.AddDbContext<ConsolidadoDbContext>(o => o.UseNpgsql(connectionString));

    /// <summary>MVP: cria o esquema na inicialização, com novas tentativas. Em produção, seriam usadas migrations.</summary>
    public static async Task InicializarAsync(IServiceProvider services, ILogger logger)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ConsolidadoDbContext>();
                await db.Database.EnsureCreatedAsync();
                return;
            }
            catch (Exception ex) when (tentativa < 10)
            {
                logger.LogWarning(ex, "Banco indisponível (tentativa {Tentativa}). Nova tentativa em 3s.", tentativa);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }
}