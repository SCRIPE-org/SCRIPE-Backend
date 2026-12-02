using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PaymentId });
        builder.HasIndex(e => new { e.TenantId, e.InvoiceId });
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey }).IsUnique();

        builder.Property(e => e.PaymentId).IsRequired();
        builder
            .HasOne<RecordedPayment>()
            .WithMany()
            .HasForeignKey(e => e.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.InvoiceId).IsRequired();
        builder
            .HasOne<CustomerInvoice>()
            .WithMany()
            .HasForeignKey(e => e.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.AllocatedAtUtc).IsRequired();
        builder.Property(e => e.IdempotencyKey).HasMaxLength(120).IsRequired();
    }
}
