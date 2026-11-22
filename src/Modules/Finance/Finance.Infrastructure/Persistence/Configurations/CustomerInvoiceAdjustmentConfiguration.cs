using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class CustomerInvoiceAdjustmentConfiguration
    : IEntityTypeConfiguration<CustomerInvoiceAdjustment>
{
    public void Configure(EntityTypeBuilder<CustomerInvoiceAdjustment> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.TransitionCode).IsRequired().HasMaxLength(16);
        builder.Property(entity => entity.AdjustedAtUtc).IsRequired();
        builder.HasIndex(entity => new
        {
            entity.TenantId,
            entity.CustomerInvoiceId,
            entity.AdjustedAtUtc,
        });
        // The bound replacement snapshot is the at-least-once outbox consumer's idempotency key.
        builder
            .HasIndex(entity => new { entity.TenantId, entity.ReplacementPriceSnapshotId })
            .IsUnique();
        builder
            .HasOne<CustomerInvoice>()
            .WithMany()
            .HasForeignKey(entity => entity.CustomerInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
