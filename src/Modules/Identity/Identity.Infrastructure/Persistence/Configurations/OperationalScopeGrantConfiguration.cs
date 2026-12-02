using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class OperationalScopeGrantConfiguration
    : IEntityTypeConfiguration<OperationalScopeGrant>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OperationalScopeGrant> builder)
    {
        builder.HasKey(g => g.Id);
        builder.Property(g => g.TargetKind).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(g => g.Reason).HasMaxLength(500);
        builder.HasIndex(g => new
        {
            g.AdminId,
            g.TenantId,
            g.TargetKind,
            g.TargetId,
            g.IsRevoked,
        });
        builder.HasIndex(g => g.ExpiresAt);
        builder.HasIndex(g => g.IsDeleted);

        builder
            .HasOne(g => g.Admin)
            .WithMany()
            .HasForeignKey(g => g.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(g => g.Tenant)
            .WithMany()
            .HasForeignKey(g => g.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
