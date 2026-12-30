using Core.Domain.Enums;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class CustomerInvoiceConfiguration : IEntityTypeConfiguration<CustomerInvoice>
{
    public void Configure(EntityTypeBuilder<CustomerInvoice> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.InvoiceNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.CustomerContactId });
        builder.HasIndex(e => new { e.TenantId, e.PayerContactId });
        // A confirmed reservation has exactly one initial receivable. This is the idempotency
        // boundary for at-least-once delivery of RSB's commercial-snapshot outbox event.
        builder.HasIndex(e => new { e.TenantId, e.ReservationId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.SourceReference }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.PriceSnapshotId });
        builder.HasIndex(e => new { e.TenantId, e.SchedulableResourceId });
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new { e.TenantId, e.SiteId });
        builder.HasIndex(e => new { e.TenantId, e.DepartmentId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.SourceEntityTypeKey,
            e.SourceEntityId,
        });

        builder.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.CustomerContactId).IsRequired();
        builder.Property(e => e.PayerContactId).IsRequired();
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();
        builder
            .Property(e => e.ScopeLevel)
            .IsRequired()
            .HasDefaultValue(OperationalScopeLevel.Tenant);
        builder.Property(e => e.SourceEntityTypeKey).HasMaxLength(128);

        builder.Property(e => e.SubtotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.DiscountAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TotalAmount).IsRequired().HasPrecision(18, 4);
        builder
            .Property(e => e.AdjustmentAmount)
            .IsRequired()
            .HasPrecision(18, 4)
            .HasDefaultValue(0m);
        builder.Property(e => e.PaidAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);

        builder.Property(e => e.IssuedAtUtc).IsRequired();
        builder.Property(e => e.Source).HasMaxLength(100);
        builder.Property(e => e.SourceReference).HasMaxLength(200);

        builder.Ignore(e => e.OutstandingAmount);
        builder.Ignore(e => e.EffectiveTotalAmount);
        builder.Ignore(e => e.CreditAmount);
    }
}
