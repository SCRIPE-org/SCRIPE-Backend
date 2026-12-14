using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures operating expense header persistence, indexes, and concurrency control.</summary>
public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.ExpenseNumber })
            .IsUnique()
            .HasDatabaseName("UX_FIN_EXP_SCOPE_NUM");
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.Status, e.ExpenseDate })
            .HasDatabaseName("IX_FIN_EXP_SCOPE_STAT_DT");
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.CategoryId, e.ExpenseDate })
            .HasDatabaseName("IX_FIN_EXP_CAT_DT");
        builder
            .HasIndex(e => new { e.TenantId, e.BranchId, e.DepartmentId, e.ExpenseDate })
            .HasDatabaseName("IX_FIN_EXP_ORG_DT");
        builder
            .HasIndex(e => new { e.TenantId, e.JournalEntryId })
            .HasDatabaseName("IX_FIN_EXP_JE");

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.ExpenseNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.ExpenseDate).IsRequired();
        builder.Property(e => e.Description).IsRequired().HasMaxLength(500);
        builder.Property(e => e.CategoryId).IsRequired();
        builder.Property(e => e.PayeeName).HasMaxLength(200);
        builder.Property(e => e.ReferenceNumber).HasMaxLength(120);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();
        builder.Property(e => e.SubtotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.PaymentMode).IsRequired();
        builder.Property(e => e.PaymentStatus).IsRequired();
        builder.Property(e => e.RejectionReason).HasMaxLength(500);
        builder.Property(e => e.JournalEntryNumber).HasMaxLength(50);
        builder.Property(e => e.CancellationReason).HasMaxLength(500);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
    }
}
