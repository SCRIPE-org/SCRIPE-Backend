using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="DeveloperProfile"/>.
/// Maps to "DeveloperProfiles" table with constraints: DeveloperName(200), Website(500),
/// SupportEmail(255), Bio(2000), StripeConnectAccountId(100), and unique TenantId index.
/// </summary>
public class DeveloperProfileConfiguration : IEntityTypeConfiguration<DeveloperProfile>
{
    /// <summary>Configures the DeveloperProfile table schema, constraints, and indexes.</summary>
    public void Configure(EntityTypeBuilder<DeveloperProfile> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DeveloperName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Website).HasMaxLength(500);
        builder.Property(x => x.SupportEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Bio).HasMaxLength(2000);
        builder.Property(x => x.StripeConnectAccountId).HasMaxLength(100);
        builder.Property(x => x.CommissionRateOverride).HasPrecision(5, 4);

        builder.HasIndex(x => x.TenantId).IsUnique();
    }
}
