using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PartyRelationshipConfiguration : IEntityTypeConfiguration<PartyRelationship>
{
    public void Configure(EntityTypeBuilder<PartyRelationship> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.SourcePartyId)
            .IsRequired();
        builder.HasOne(e => e.SourcePartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.SourcePartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.TargetPartyId)
            .IsRequired();
        builder.HasOne(e => e.TargetPartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.TargetPartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.RelationshipType)
            .IsRequired();
        builder.Property(e => e.ValidFrom)
            .IsRequired();

    }
}
