
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for ConnectPlatformSettings records.
/// </summary>
public class ConnectPlatformSettingsConfiguration : IEntityTypeConfiguration<ConnectPlatformSettings>
{
    public void Configure(EntityTypeBuilder<ConnectPlatformSettings> builder)
    {
        builder.ToTable("ConnectPlatformSettings");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.GlobalCommissionRate).HasPrecision(5, 4).HasColumnType("decimal(5,4)");

        // No complex indexes needed — singleton access is always by PK
        builder.HasIndex(s => s.IsDeleted);

        // NOTE: Initial seed is handled by EntitlementsStartupSeeder, not HasData.
        // Using HasData for singletons can cause cross-entity ID conflicts in EF.
    }
}