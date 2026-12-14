using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures expense allocation line persistence and foreign keys.</summary>
public class ExpenseLineConfiguration : IEntityTypeConfiguration<ExpenseLine>
{
    public void Configure(EntityTypeBuilder<ExpenseLine> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.ExpenseId, e.LineNumber })
            .IsUnique()
            .HasDatabaseName("UX_FIN_EXPLN_EXP_NUM");
        builder
            .HasIndex(e => new { e.TenantId, e.ExpenseAccountId, e.CategoryId })
            .HasDatabaseName("IX_FIN_EXPLN_CAT_ACCT");
        builder
            .HasIndex(e => new { e.TenantId, e.BranchId, e.DepartmentId })
            .HasDatabaseName("IX_FIN_EXPLN_ORG");

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.ExpenseId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.LineNumber).IsRequired();
        builder.Property(e => e.ExpenseAccountId).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(300);
        builder.Property(e => e.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);

        builder
            .HasOne<Expense>()
            .WithMany()
            .HasForeignKey(e => e.ExpenseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
