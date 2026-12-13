using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>Configures accounting period persistence, scoped uniqueness, and concurrency control.</summary>
public class AccountingPeriodConfiguration : IEntityTypeConfiguration<AccountingPeriod>
{
    public void Configure(EntityTypeBuilder<AccountingPeriod> builder)
    {
        builder.HasKey(e => e.Id);
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.Code })
            .IsUnique()
            .HasDatabaseName("UX_FIN_PERIOD_SCOPE_CODE");
        builder
            .HasIndex(e => new { e.TenantId, e.LegalEntityId, e.FiscalYear, e.PeriodNumber })
            .IsUnique()
            .HasDatabaseName("UX_FIN_PERIOD_FISCAL_NUM");
        builder.HasIndex(e => new { e.TenantId, e.LegalEntityId, e.StartDate, e.EndDate });

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.LegalEntityId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(32);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.FiscalYear).IsRequired();
        builder.Property(e => e.PeriodNumber).IsRequired();
        builder.Property(e => e.StartDate).IsRequired();
        builder.Property(e => e.EndDate).IsRequired();
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
    }
}
