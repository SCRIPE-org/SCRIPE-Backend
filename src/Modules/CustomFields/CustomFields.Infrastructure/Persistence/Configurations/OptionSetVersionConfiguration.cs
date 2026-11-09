using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for OptionSetVersion (P-4). Mirrors FieldVersionConfiguration, including
/// the (parent, VersionNumber) unique index and the (parent, Status) index that supports
/// "get the currently Published version for this set".
/// </summary>
public sealed class OptionSetVersionConfiguration : IEntityTypeConfiguration<OptionSetVersion>
{
    public void Configure(EntityTypeBuilder<OptionSetVersion> builder)
    {
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Status).IsRequired();
        builder.Property(v => v.ConcurrencyStamp).IsConcurrencyToken();

        // Same module and DbContext, so a real FK is legal. Cascade is safe here: this is the only
        // cascading path into this table.
        builder
            .HasOne(v => v.OptionSetNavigation)
            .WithMany()
            .HasForeignKey(v => v.OptionSetId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(v => v.TenantId);
        builder.HasIndex(v => new { v.OptionSetId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => new { v.OptionSetId, v.Status });
    }
}
