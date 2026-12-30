using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantMembership records.
/// </summary>
public class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TenantMembership> builder)
    {
        builder.HasKey(m => m.Id);

        builder.Property(m => m.EffectiveRoleCode).HasMaxLength(50);

        builder.HasIndex(m => new { m.UserId, m.MemberTenantId }).IsUnique();
        builder.HasIndex(m => m.UserId);
        builder.HasIndex(m => m.MemberTenantId);
        builder.HasIndex(m => m.ExpiresAt);
        builder.HasIndex(m => m.IsDeleted);

        builder
            .HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(m => m.MemberTenant)
            .WithMany()
            .HasForeignKey(m => m.MemberTenantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
