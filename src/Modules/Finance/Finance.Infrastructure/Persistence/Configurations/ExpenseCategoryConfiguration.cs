using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures expense category persistence, unique code constraint, and hierarchy.</summary>
public class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.Code })
            .IsUnique()
            .HasDatabaseName("UX_FIN_EXPCAT_SCOPE_CODE");
        builder
            .HasIndex(e => new { e.TenantId, e.ParentCategoryId })
            .HasDatabaseName("IX_FIN_EXPCAT_PARENT");
        builder
            .HasIndex(e => new { e.TenantId, e.DefaultExpenseAccountId })
            .HasDatabaseName("IX_FIN_EXPCAT_ACCT");

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(40);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.DefaultExpenseAccountId).IsRequired();
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
    }
}
