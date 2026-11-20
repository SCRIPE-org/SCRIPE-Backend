using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Tenant records.
/// </summary>
public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Address).HasMaxLength(500);
        builder.Property(t => t.HierarchyPath).HasMaxLength(1000);
        builder.Property(t => t.CountryCode).HasMaxLength(2);
        builder.Property(t => t.TimeZone).HasMaxLength(50);

        builder
            .Property(t => t.Kind)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(TenantKind.Customer);

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.Kind);
        builder.HasIndex(t => t.ParentTenantId);
        builder.HasIndex(t => t.HierarchyPath);
        builder.HasIndex(t => t.IsDeleted);
        builder.HasIndex(t => new { t.IsDeleted, t.HierarchyPath });
        builder.HasIndex(t => new { t.IsDeleted, t.ParentTenantId });

        builder
            .HasOne(t => t.ParentTenant)
            .WithMany(t => t.ChildTenants)
            .HasForeignKey(t => t.ParentTenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
