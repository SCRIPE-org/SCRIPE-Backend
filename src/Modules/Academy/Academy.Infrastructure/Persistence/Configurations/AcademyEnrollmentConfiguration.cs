using Academy.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AcademyEnrollmentConfiguration : IEntityTypeConfiguration<AcademyEnrollment>
{
    public void Configure(EntityTypeBuilder<AcademyEnrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.PriceCurrency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.PriceAmount).HasPrecision(18, 2);
        builder.Property(e => e.FinanceInvoiceReference).HasMaxLength(100);
        builder.Property(e => e.PayerContactId);
        builder.Property(e => e.TrialId);
        builder.Property(e => e.Notes).HasMaxLength(1000);
        builder.Property(e => e.IsAgeOverride).IsRequired().HasDefaultValue(false);

        builder
            .Property(e => e.SettlementMode)
            .IsRequired()
            .HasDefaultValue(CommercialSettlementMode.NativeFinance);
        builder
            .Property(e => e.ExternalSettlementStatus)
            .IsRequired()
            .HasDefaultValue(ExternalSettlementStatus.NotApplicable);
        builder.Property(e => e.ExternalSettlementReference).HasMaxLength(200);
        builder.Property(e => e.ExternalSettlementConfirmedAtUtc);
        builder.Property(e => e.ExternalSettlementConfirmedByActorId);

        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.AthleteId,
                e.OfferingId,
            })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.OfferingId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => new { e.TenantId, e.BillingStatus });
        builder.HasIndex(e => new { e.TenantId, e.PayerContactId });
    }
}
