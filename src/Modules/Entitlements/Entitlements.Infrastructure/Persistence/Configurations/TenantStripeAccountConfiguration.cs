
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantStripeAccount records.
/// </summary>
public class TenantStripeAccountConfiguration : IEntityTypeConfiguration<TenantStripeAccount>
{
    public void Configure(EntityTypeBuilder<TenantStripeAccount> builder)
    {
        builder.ToTable("TenantStripeAccounts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.StripeAccountId).HasMaxLength(255).IsRequired();
        builder.Property(a => a.AccountType).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.OnboardingStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.DisabledReason).HasMaxLength(1000);
        builder.Property(a => a.DefaultCurrency).HasMaxLength(3);
        builder.Property(a => a.Country).HasMaxLength(2);
        builder.Property(a => a.CommissionRate).HasColumnType("decimal(5,4)");
        builder.Property(a => a.TotalPayoutsAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");

        builder.HasIndex(a => a.TenantId).IsUnique();
        builder.HasIndex(a => a.StripeAccountId).IsUnique();
        builder.HasIndex(a => a.OnboardingStatus);
        builder.HasIndex(a => a.IsDeleted);

        builder.Ignore(a => a.IsFullyOnboarded);
    }
}