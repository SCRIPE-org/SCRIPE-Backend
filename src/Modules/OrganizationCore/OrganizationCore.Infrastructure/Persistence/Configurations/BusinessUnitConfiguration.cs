using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BusinessUnitConfiguration : IEntityTypeConfiguration<BusinessUnit>
{
    public void Configure(EntityTypeBuilder<BusinessUnit> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200);
        builder.Property(e => e.LegalEntityId)
            .IsRequired();
        builder.HasOne(e => e.LegalEntityNavigation)
            .WithMany()
            .HasForeignKey(e => e.LegalEntityId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.ParentBusinessUnitNavigation)
            .WithMany()
            .HasForeignKey(e => e.ParentBusinessUnitId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
