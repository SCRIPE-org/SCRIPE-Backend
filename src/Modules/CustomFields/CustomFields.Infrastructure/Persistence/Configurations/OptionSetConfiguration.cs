using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for OptionSet (P-4). Widths mirror FieldGroupConfiguration, since a set is
/// the same kind of tenant-or-platform-owned, stable-keyed parent.
///
/// Indexes are left to EF's default naming, following nine of the ten configurations in this folder.
/// The one exception, EntityFieldValueOptionConfiguration, names them because ITS defaults would
/// truncate past PostgreSql's 63-character identifier limit and collide. The longest name generated
/// here is FK_OptionSetItems_OptionSetVersions_OptionSetVersionId at 54 characters, so that hazard
/// does not apply -- checked rather than assumed.
/// </summary>
public sealed class OptionSetConfiguration : IEntityTypeConfiguration<OptionSet>
{
    public void Configure(EntityTypeBuilder<OptionSet> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.StableKey).IsRequired().HasMaxLength(100);
        builder.Property(s => s.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(s => s.LabelAr).HasMaxLength(200);
        builder.Property(s => s.Description).HasMaxLength(1000);
        builder.Property(s => s.IsSystemManaged).IsRequired();

        builder.Property(s => s.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasIndex(s => s.TenantId);

        // Backstop for tenant-owned sets only. A unique index over a nullable TenantId is
        // auto-filtered to "TenantId IS NOT NULL" on SqlServer and Oracle and treats NULLs as
        // distinct on PostgreSql, so two platform-global sets could share a StableKey with no
        // database protection on any provider -- exactly the row 6.5 situation. The create
        // handler's application-level guard is the real enforcement for platform sets.
        builder.HasIndex(s => new { s.TenantId, s.StableKey }).IsUnique();
    }
}
