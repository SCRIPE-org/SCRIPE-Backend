using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for MenuItem records.
/// </summary>
public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("MenuItems");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Slug).IsRequired().HasMaxLength(100);
        builder.Property(m => m.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(m => m.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(m => m.Href).HasMaxLength(500);
        builder.Property(m => m.Icon).HasMaxLength(100);
        builder.Property(m => m.Resource).HasMaxLength(100);
        builder.Property(m => m.TenantScopeJson).HasMaxLength(2000);
        builder.Property(m => m.FeatureFlag).HasMaxLength(100);
        builder.Property(m => m.RequiresTenantContext).HasDefaultValue(false);
        builder.Property(m => m.IsSystem).HasDefaultValue(true);

        builder.HasIndex(m => m.Slug).IsUnique();
        builder.HasIndex(m => m.IsDeleted);
        builder.HasIndex(m => m.ParentMenuItemId);
        builder.HasIndex(m => m.WorkspaceId);

        // Self-referencing relationship
        builder
            .HasOne(m => m.ParentMenuItem)
            .WithMany(m => m.Children)
            .HasForeignKey(m => m.ParentMenuItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Workspace FK — nullable so existing items without a workspace keep working
        builder
            .HasOne(m => m.Workspace)
            .WithMany(w => w.MenuItems)
            .HasForeignKey(m => m.WorkspaceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}