using FluxoCaixa.Lancamentos.Domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace FluxoCaixa.Lancamentos.Api.Infrastructure;

public class LancamentosDbContext(DbContextOptions<LancamentosDbContext> options) : DbContext(options)
{
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<ControleFechamento> ControlesFechamento => Set<ControleFechamento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Lancamento>(e =>
        {
            e.ToTable("lancamento");
            e.HasKey(x => x.Id);
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Natureza).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Valor).HasPrecision(18, 2);
            e.Property(x => x.Descricao).HasMaxLength(Lancamento.TamanhoMaximoDescricao).IsRequired();
            e.Property(x => x.Usuario).HasMaxLength(100).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);

            e.HasIndex(x => x.DataCompetencia);

            // RN17: a mesma chave de idempotência gera um único lançamento.
            e.HasIndex(x => x.IdempotencyKey).IsUnique();

            // RN07: um lançamento só pode ter um estorno.
            e.HasIndex(x => x.LancamentoReferenciaId)
                .IsUnique()
                .HasFilter("\"Natureza\" = 'Estorno'");
        });

        modelBuilder.Entity<ControleFechamento>(e =>
        {
            e.ToTable("controle_fechamento");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.FechadoPor).HasMaxLength(100);
            e.HasData(new { Id = ControleFechamento.IdUnico });
        });

        // Tabelas do outbox transacional (MassTransit).
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}