using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PartyOrganizationConfiguration : IEntityTypeConfiguration<PartyOrganization>
{
    public void Configure(EntityTypeBuilder<PartyOrganization> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.HasIndex(e => e.PartyId).IsUnique();
        builder.Property(e => e.PartyId)
            .IsRequired();
        builder.HasOne(e => e.PartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(e => e.LegalName)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(e => e.TaxId)
            .HasMaxLength(100);

    }
}
