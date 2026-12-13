using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures double-entry journal header persistence and indexes.</summary>
public class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.EntryNumber })
            .IsUnique()
            .HasDatabaseName("UX_FIN_JE_SCOPE_NUM");
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.AccountingPeriodId, e.EntryDate });
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.Status, e.EntryDate });
        builder.HasIndex(e => new { e.TenantId, e.ReversalOfEntryId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.LegalEntityId,
            e.SourceModule,
            e.SourceReference,
        });

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.AccountingPeriodId).IsRequired();
        builder.Property(e => e.EntryNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.EntryDate).IsRequired();
        builder.Property(e => e.Description).IsRequired().HasMaxLength(500);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();
        builder.Property(e => e.Reference).HasMaxLength(120);
        builder.Property(e => e.SourceModule).HasMaxLength(80);
        builder.Property(e => e.SourceReference).HasMaxLength(120);
        builder.Property(e => e.ReversalReason).HasMaxLength(500);
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.TotalDebit).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TotalCredit).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
    }
}
