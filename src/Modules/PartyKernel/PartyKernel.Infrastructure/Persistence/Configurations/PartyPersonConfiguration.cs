using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PartyPersonConfiguration : IEntityTypeConfiguration<PartyPerson>
{
    public void Configure(EntityTypeBuilder<PartyPerson> builder)
    {
        builder.HasKey(e => e.Id);

        // PartyPerson is an AggregateRoot to raise EntityDeletedEvent on deletion.
        // DomainEvents is behaviour, not state -- without this Ignore, EF would try to map the
        // collection and fail the model build. Same line as CustomerAccountConfiguration:46.
        builder.Ignore(e => e.DomainEvents);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.HasIndex(e => e.PartyId).IsUnique();
        builder.Property(e => e.PartyId).IsRequired();
        builder
            .HasOne(e => e.PartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(e => e.FullName).HasMaxLength(300);
        builder.Property(e => e.GivenName).HasMaxLength(150);
        builder.Property(e => e.MiddleNames).HasMaxLength(300);
        builder.Property(e => e.FamilyName).HasMaxLength(150);
        builder.Property(e => e.FirstName).HasMaxLength(150);
        builder.Property(e => e.LastName).HasMaxLength(150);
    }
}
