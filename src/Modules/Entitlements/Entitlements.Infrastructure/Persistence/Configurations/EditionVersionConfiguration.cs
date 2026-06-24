
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for EditionVersion records.
/// </summary>
public class EditionVersionConfiguration : IEntityTypeConfiguration<EditionVersion>
{
    public void Configure(EntityTypeBuilder<EditionVersion> builder)
    {
        builder.ToTable("EditionVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.ChangeNotes).HasMaxLength(2000);
        builder.Property(v => v.RolloutStrategy).HasConversion<string>().HasMaxLength(50);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(v => v.FeatureValuesJson).HasMaxLength(4000).IsRequired();
        builder.Property(v => v.PricingSnapshotJson).HasMaxLength(8000);

        builder.HasIndex(v => new { v.EditionId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.IsDeleted);

        builder
            .HasOne(v => v.Edition)
            .WithMany(e => e.Versions)
            .HasForeignKey(v => v.EditionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}