using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PartyRoleConfiguration : IEntityTypeConfiguration<PartyRole>
{
    public void Configure(EntityTypeBuilder<PartyRole> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PartyId)
            .IsRequired();
        builder.HasOne(e => e.PartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(e => e.RoleType)
            .IsRequired();
        builder.Property(e => e.ValidFrom)
            .IsRequired();

    }
}
