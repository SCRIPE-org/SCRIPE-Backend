using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmLegacyOrigin"/>.
/// </summary>
public class CrmLegacyOriginConfiguration : IEntityTypeConfiguration<CrmLegacyOrigin>
{
    public void Configure(EntityTypeBuilder<CrmLegacyOrigin> builder)
    {
        builder.ToTable("crm_legacy_origins");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.LegacyTable,
                e.LegacyId,
            })
            .IsUnique();

        builder.Property(e => e.LegacyTable).IsRequired().HasMaxLength(64);

        builder.Property(e => e.LegacyId).IsRequired().HasMaxLength(128);

        builder.Property(e => e.CrmEntityType).IsRequired().HasMaxLength(32);

        builder.Property(e => e.MigratedAtUtc).IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
