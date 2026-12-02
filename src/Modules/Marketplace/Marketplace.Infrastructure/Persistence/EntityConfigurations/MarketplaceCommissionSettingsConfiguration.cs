using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for the <see cref="MarketplaceCommissionSettings"/> singleton.
/// </summary>
public class MarketplaceCommissionSettingsConfiguration
    : IEntityTypeConfiguration<MarketplaceCommissionSettings>
{
    public void Configure(EntityTypeBuilder<MarketplaceCommissionSettings> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GlobalCommissionRate).HasPrecision(5, 4);
    }
}
