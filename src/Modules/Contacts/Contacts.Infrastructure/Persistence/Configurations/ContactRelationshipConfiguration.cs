using Contacts.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Contacts.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ContactRelationshipConfiguration : IEntityTypeConfiguration<ContactRelationship>
{
    public void Configure(EntityTypeBuilder<ContactRelationship> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.SourceContactId).IsRequired();
        builder
            .HasOne(e => e.SourceContactNavigation)
            .WithMany()
            .HasForeignKey(e => e.SourceContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.TargetContactId).IsRequired();
        builder
            .HasOne(e => e.TargetContactNavigation)
            .WithMany()
            .HasForeignKey(e => e.TargetContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.RelationshipType).IsRequired();
        builder.Property(e => e.ValidFrom).IsRequired();
    }
}
