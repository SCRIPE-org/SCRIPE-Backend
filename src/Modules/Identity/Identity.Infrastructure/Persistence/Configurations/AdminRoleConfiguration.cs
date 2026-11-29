using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AdminRole records.
/// </summary>
public class AdminRoleConfiguration : IEntityTypeConfiguration<AdminRole>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AdminRole> builder)
    {
        builder.HasKey(ar => ar.Id);

        builder
            .HasIndex(ar => new
            {
                ar.AdminId,
                ar.RoleId,
                ar.TenantId,
            })
            .IsUnique();
        builder.HasIndex(ar => ar.ExpiresAt);
        builder.HasIndex(ar => ar.AdminId);
        builder.HasIndex(ar => ar.RoleId);
        builder.HasIndex(ar => ar.TenantId);
        builder.HasIndex(ar => ar.IsDeleted);

        builder
            .HasOne(ar => ar.Tenant)
            .WithMany(t => t.AdminRoles)
            .HasForeignKey(ar => ar.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
