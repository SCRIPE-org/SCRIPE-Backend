using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures journal entry line persistence and general ledger lookup indexes.</summary>
public class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.JournalEntryId, e.LineNumber })
            .IsUnique()
            .HasDatabaseName("UX_FIN_JEL_ENTRY_LINE");
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.AccountingAccountId });
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new { e.TenantId, e.DepartmentId });

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.JournalEntryId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.AccountingAccountId).IsRequired();
        builder.Property(e => e.LineNumber).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(300);
        builder.Property(e => e.DebitAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.CreditAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
    }
}
