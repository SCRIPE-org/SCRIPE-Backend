using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class CustomerAgreementRateConfiguration : IEntityTypeConfiguration<CustomerAgreementRate>
{
    public void Configure(EntityTypeBuilder<CustomerAgreementRate> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.OfferingId).IsRequired();
        builder
            .HasOne<Offering>()
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cross-module id (Contacts ContactId) — indexed, never FK'd (AGENTS.md Â§6.1).
        builder.Property(e => e.ContactId).IsRequired();
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.ContactId,
            e.OfferingId,
        });

        // Cross-module id (FacilityOperations.BookingAgreement) — indexed, never FK'd. Nullable.
        builder.Property(e => e.AgreementId).IsRequired(false);
        builder.HasIndex(e => e.AgreementId);

        builder.Property(e => e.UnitPrice).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();

        builder.Property(e => e.EffectiveFromUtc).IsRequired();
        builder.Property(e => e.EffectiveToUtc).IsRequired(false);
        builder.HasIndex(e => new { e.EffectiveFromUtc, e.EffectiveToUtc });
    }
}
