using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for UserGroupRestriction records.
/// </summary>
public class UserGroupRestrictionConfiguration : IEntityTypeConfiguration<UserGroupRestriction>
{
    public void Configure(EntityTypeBuilder<UserGroupRestriction> builder)
    {
        builder.ToTable("UserGroupRestrictions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.PermissionCode).IsRequired().HasMaxLength(100);
        builder.Property(r => r.RestrictedFieldsJson).IsRequired().HasMaxLength(2000);

        builder.HasIndex(r => r.UserGroupId);
        builder.HasIndex(r => r.IsDeleted);

        builder
            .HasOne(r => r.UserGroup)
            .WithMany(g => g.UserGroupRestrictions)
            .HasForeignKey(r => r.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}