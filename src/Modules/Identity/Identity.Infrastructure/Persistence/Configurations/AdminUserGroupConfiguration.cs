using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AdminUserGroup records.
/// </summary>
public class AdminUserGroupConfiguration : IEntityTypeConfiguration<AdminUserGroup>
{
    public void Configure(EntityTypeBuilder<AdminUserGroup> builder)
    {
        builder.ToTable("AdminUserGroups");
        builder.HasKey(aug => aug.Id);

        builder.HasIndex(aug => new { aug.AdminId, aug.UserGroupId }).IsUnique();
        builder.HasIndex(aug => aug.AdminId);
        builder.HasIndex(aug => aug.UserGroupId);
        builder.HasIndex(aug => aug.IsDeleted);

        builder
            .HasOne(aug => aug.Admin)
            .WithMany(a => a.AdminUserGroups)
            .HasForeignKey(aug => aug.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(aug => aug.UserGroup)
            .WithMany(g => g.AdminUserGroups)
            .HasForeignKey(aug => aug.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}