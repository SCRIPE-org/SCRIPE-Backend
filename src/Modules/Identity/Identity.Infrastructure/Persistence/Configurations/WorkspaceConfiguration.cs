using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Workspace records.
/// </summary>
public class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.HasKey(w => w.Id);

        builder.Property(w => w.Key).IsRequired().HasMaxLength(50);
        builder.Property(w => w.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(w => w.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Icon).HasMaxLength(100);
        builder.Property(w => w.IsSystem).HasDefaultValue(true);
        builder.Property(w => w.IsEnabled).HasDefaultValue(true);
        // Store as string for cross-DB readability (Oracle VARCHAR2, PostgreSQL text, SQL Server nvarchar)
        builder
            .Property(w => w.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(WorkspaceType.Admin);
        builder.Property(w => w.FeatureFlag).HasMaxLength(100);
        builder.Property(w => w.HomeRoute).HasMaxLength(500);
        builder.Property(w => w.PlatformHomeRoute).HasMaxLength(500);
        builder.Property(w => w.RequiredPermission).HasMaxLength(200);
        // Store ContextScope as string for cross-DB compatibility (same pattern as Type)
        builder
            .Property(w => w.ContextScope)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(WorkspaceContextScope.Both);

        // Key is the natural sync identifier — globally unique
        builder.HasIndex(w => w.Key).IsUnique();
        builder.HasIndex(w => w.SortOrder);
        builder.HasIndex(w => w.IsEnabled);
        builder.HasIndex(w => w.IsDeleted);
    }
}
