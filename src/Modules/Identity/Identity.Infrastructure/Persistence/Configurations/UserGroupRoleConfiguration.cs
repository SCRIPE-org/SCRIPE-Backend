using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for UserGroupRole records.
/// </summary>
public class UserGroupRoleConfiguration : IEntityTypeConfiguration<UserGroupRole>
{
    public void Configure(EntityTypeBuilder<UserGroupRole> builder)
    {
        builder.ToTable("UserGroupRoles");
        builder.HasKey(ugr => ugr.Id);

        builder.HasIndex(ugr => new { ugr.UserGroupId, ugr.RoleId }).IsUnique();
        builder.HasIndex(ugr => ugr.UserGroupId);
        builder.HasIndex(ugr => ugr.RoleId);
        builder.HasIndex(ugr => ugr.IsDeleted);

        builder
            .HasOne(ugr => ugr.UserGroup)
            .WithMany(g => g.UserGroupRoles)
            .HasForeignKey(ugr => ugr.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(ugr => ugr.Role)
            .WithMany(r => r.UserGroupRoles)
            .HasForeignKey(ugr => ugr.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}