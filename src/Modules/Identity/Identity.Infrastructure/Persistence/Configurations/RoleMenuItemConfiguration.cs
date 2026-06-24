using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RoleMenuItem records.
/// </summary>
public class RoleMenuItemConfiguration : IEntityTypeConfiguration<RoleMenuItem>
{
    public void Configure(EntityTypeBuilder<RoleMenuItem> builder)
    {
        builder.ToTable("RoleMenuItems");
        builder.HasKey(rm => rm.Id);

        builder.HasIndex(rm => new { rm.RoleId, rm.MenuItemId }).IsUnique();
        builder.HasIndex(rm => rm.RoleId);
        builder.HasIndex(rm => rm.MenuItemId);

        builder
            .HasOne(rm => rm.Role)
            .WithMany(r => r.RoleMenuItems)
            .HasForeignKey(rm => rm.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(rm => rm.MenuItem)
            .WithMany(m => m.RoleMenuItems)
            .HasForeignKey(rm => rm.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}