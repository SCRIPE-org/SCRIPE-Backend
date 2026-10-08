using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class RecordedPaymentConfiguration : IEntityTypeConfiguration<RecordedPayment>
{
    public void Configure(EntityTypeBuilder<RecordedPayment> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PaymentNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.PayerPartyId });
        builder.HasIndex(e => new { e.TenantId, e.ReservationId });
        builder.HasIndex(e => new { e.TenantId, e.SchedulableResourceId });

        builder.Property(e => e.PaymentNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.Method).IsRequired();
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();
        builder.Property(e => e.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.AllocatedAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);
        builder.Property(e => e.PayerPartyId).IsRequired();
        builder.Property(e => e.RecordedAtUtc).IsRequired();
        builder.Property(e => e.RecordedByActorId).IsRequired();
        builder.Property(e => e.IdempotencyKey).IsRequired().HasMaxLength(120);
        builder.Property(e => e.ExternalReference).HasMaxLength(200);
        builder.Property(e => e.Reason).HasMaxLength(500);

        builder.Ignore(e => e.UnallocatedAmount);
    }
}
