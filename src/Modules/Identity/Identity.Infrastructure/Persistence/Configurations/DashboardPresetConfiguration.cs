using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DashboardPreset records.
/// </summary>
public class DashboardPresetConfiguration : IEntityTypeConfiguration<DashboardPreset>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DashboardPreset> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Slug).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Category).HasMaxLength(50);
        builder.Property(p => p.ThemeDataJson).HasMaxLength(50000);
        builder.Property(p => p.AccentColor).HasMaxLength(20);
        builder.Property(p => p.PreviewImageUrl).HasMaxLength(500);
        builder.Property(p => p.TagsJson).HasMaxLength(500);

        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.IsSystem);
        builder.HasIndex(p => p.Category);
        builder.HasIndex(p => p.IsDeleted);
        builder.HasIndex(p => new
        {
            p.TenantId,
            p.IsDeleted,
            p.IsActive,
        });

        builder
            .HasOne(p => p.Tenant)
            .WithMany()
            .HasForeignKey(p => p.TenantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
