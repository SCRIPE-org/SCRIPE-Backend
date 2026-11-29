using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PaymentRefundConfiguration : IEntityTypeConfiguration<PaymentRefund>
{
    public void Configure(EntityTypeBuilder<PaymentRefund> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder
            .Property(entity => entity.CurrencyCode)
            .IsRequired()
            .HasMaxLength(3)
            .IsFixedLength();
        builder.Property(entity => entity.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.IdempotencyKey).IsRequired().HasMaxLength(120);
        builder.Property(entity => entity.Reason).IsRequired().HasMaxLength(500);
        builder.Property(entity => entity.ExternalReference).HasMaxLength(200);
        builder.HasIndex(entity => new { entity.TenantId, entity.IdempotencyKey }).IsUnique();
        builder.HasIndex(entity => new
        {
            entity.TenantId,
            entity.RecordedPaymentId,
            entity.CustomerInvoiceId,
        });
        builder
            .HasOne<RecordedPayment>()
            .WithMany()
            .HasForeignKey(entity => entity.RecordedPaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<CustomerInvoice>()
            .WithMany()
            .HasForeignKey(entity => entity.CustomerInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
