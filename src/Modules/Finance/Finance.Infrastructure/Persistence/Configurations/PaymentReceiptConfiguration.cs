using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PaymentReceiptConfiguration : IEntityTypeConfiguration<PaymentReceipt>
{
    public void Configure(EntityTypeBuilder<PaymentReceipt> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.ReceiptNumber).IsRequired().HasMaxLength(50);
        builder.Property(entity => entity.IdempotencyKey).IsRequired().HasMaxLength(120);
        builder.Property(entity => entity.AcknowledgementNotes).HasMaxLength(500);
        builder.HasIndex(entity => new { entity.TenantId, entity.ReceiptNumber }).IsUnique();
        builder.HasIndex(entity => new { entity.TenantId, entity.IdempotencyKey }).IsUnique();
        builder
            .HasOne<RecordedPayment>()
            .WithMany()
            .HasForeignKey(entity => entity.RecordedPaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.TenantId, entity.RecordedPaymentId });
    }
}
