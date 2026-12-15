using Fiscal.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Fiscal.Api.Infrastructure;

/// <summary>
/// EF Core sobre SQL Server (produção/compose) ou InMemory (dev/testes,
/// quando Database:Provider != SqlServer). O modelo é o mesmo nos dois.
/// </summary>
public class FiscalDbContext : DbContext
{
    public FiscalDbContext(DbContextOptions<FiscalDbContext> options) : base(options) { }

    public DbSet<DocumentoFiscal> Documentos => Set<DocumentoFiscal>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DocumentoFiscal>(e =>
        {
            e.ToTable("DocumentosFiscais");
            e.HasKey(d => d.Id);
            e.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(10);
            e.Property(d => d.EmitenteCnpj).HasMaxLength(14);
            e.Property(d => d.Status).HasMaxLength(30);
            e.Property(d => d.ChaveAcesso).HasMaxLength(44);
            e.Property(d => d.ValorTotal).HasPrecision(18, 2);
            e.Property(d => d.ValorImposto).HasPrecision(18, 2);
            e.Property(d => d.IdempotencyKey).HasMaxLength(100);
            // Idempotência: reenvio com a mesma chave não duplica o documento.
            e.HasIndex(d => d.IdempotencyKey).IsUnique();
            e.HasIndex(d => new { d.EmitenteCnpj, d.CriadoEm });
        });

        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages");
            e.HasKey(m => m.Id);
            e.Property(m => m.Topic).HasMaxLength(200);
            e.Property(m => m.Key).HasMaxLength(100);
            e.Property(m => m.EventType).HasMaxLength(100);
            // Índice do dispatcher: pendentes em ordem de criação.
            e.HasIndex(m => new { m.PublicadoEm, m.CriadoEm });
        });
    }
}
