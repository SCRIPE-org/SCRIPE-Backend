using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>Configures commission charge attempts and database idempotency constraints.</summary>
/// <summary>
/// Represents the CommissionChargeAttemptConfiguration type.
/// </summary>
public sealed class CommissionChargeAttemptConfiguration
    : IEntityTypeConfiguration<CommissionChargeAttempt>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CommissionChargeAttempt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Gateway).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
        // Matches CommissionInvoice.TotalCommission's (18,4) precision — a charge attempt
        // against an invoice must not silently truncate the 4th decimal place.
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.GatewayOrderId).HasMaxLength(255);
        builder.Property(x => x.GatewayTransactionId).HasMaxLength(255);
        builder.Property(x => x.FailureReason).HasMaxLength(1000);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

        builder
            .HasOne(x => x.CommissionInvoice)
            .WithMany()
            .HasForeignKey(x => x.CommissionInvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.CommissionInvoiceId, x.Sequence }).IsUnique();
        builder.HasIndex(x => new { x.Status, x.ChargeStartedAt });
        builder.HasIndex(x => x.GatewayOrderId);
        builder.HasIndex(x => x.GatewayTransactionId);
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.IsDeleted);
    }
}
