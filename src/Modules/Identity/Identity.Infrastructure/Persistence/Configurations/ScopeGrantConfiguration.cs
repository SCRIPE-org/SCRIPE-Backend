using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for ScopeGrant records.
/// </summary>
public class ScopeGrantConfiguration : IEntityTypeConfiguration<ScopeGrant>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ScopeGrant> builder)
    {
        builder.HasKey(g => g.Id);
        builder.Ignore(g => g.DomainEvents);

        builder.Property(g => g.Scope).IsRequired().HasMaxLength(50);
        builder.Property(g => g.RecordScope).HasMaxLength(32);
        builder.Property(g => g.Reason).HasMaxLength(500);

        builder.HasIndex(g => new
        {
            g.AdminId,
            g.PermissionId,
            g.IsRevoked,
        });
        builder.HasIndex(g => g.AdminId);
        builder.HasIndex(g => g.TenantId).HasDatabaseName("IX_scope_grants_tenant_id");
        builder.HasIndex(g => g.DelegationId);
        builder.HasIndex(g => g.ExpiresAt);
        builder.HasIndex(g => g.IsDeleted);

        builder
            .HasOne(g => g.Admin)
            .WithMany()
            .HasForeignKey(g => g.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(g => g.Permission)
            .WithMany()
            .HasForeignKey(g => g.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
