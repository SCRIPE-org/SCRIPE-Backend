using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AdminUserGroup records.
/// </summary>
public class AdminUserGroupConfiguration : IEntityTypeConfiguration<UserGroupMembership>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UserGroupMembership> builder)
    {
        builder.HasKey(aug => aug.Id);

        builder.HasIndex(aug => new { aug.UserId, aug.UserGroupId }).IsUnique();
        builder.HasIndex(aug => aug.UserId);
        builder.HasIndex(aug => aug.UserGroupId);
        builder.HasIndex(aug => aug.IsDeleted);

        builder
            .HasOne(aug => aug.User)
            .WithMany(a => a.UserGroupMemberships)
            .HasForeignKey(aug => aug.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(aug => aug.UserGroup)
            .WithMany(g => g.UserGroupMemberships)
            .HasForeignKey(aug => aug.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
