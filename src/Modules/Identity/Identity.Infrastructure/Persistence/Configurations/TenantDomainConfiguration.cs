using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantDomain records.
/// </summary>
public class TenantDomainConfiguration : IEntityTypeConfiguration<TenantDomain>
{
    /// <summary>
    /// Configures the <see cref="TenantDomain"/> entity mapping.
    /// </summary>
    public void Configure(EntityTypeBuilder<TenantDomain> builder)
    {
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Domain).IsRequired().HasMaxLength(253);
        builder.Property(d => d.Type).IsRequired().HasMaxLength(10);
        builder.Property(d => d.VerificationToken).HasMaxLength(200);
        builder.Property(d => d.RedirectTo).HasMaxLength(253);
        builder.Property(d => d.RedirectStatusCode);
        builder.Property(d => d.RevalidationFailureCount).IsRequired().HasDefaultValue(0);
        builder.Property(d => d.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        // Globally unique domain
        builder.HasIndex(d => d.Domain).IsUnique();
        builder.HasIndex(d => d.TenantId);
        builder.HasIndex(d => new { d.TenantId, d.IsPrimary });

        builder
            .HasOne(d => d.Tenant)
            .WithMany(t => t.Domains)
            .HasForeignKey(d => d.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
