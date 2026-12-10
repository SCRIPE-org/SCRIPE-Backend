using Core.Domain.Enums;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for <see cref="PaymentRefundLine"/> in the database.
/// </summary>
public sealed class PaymentRefundLineConfiguration : IEntityTypeConfiguration<PaymentRefundLine>
{
    public void Configure(EntityTypeBuilder<PaymentRefundLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PaymentRefundId,
                e.CustomerInvoiceLineId,
            })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.CustomerInvoiceLineId });
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new { e.TenantId, e.FacilityResourceProfileId });

        builder.Property(e => e.PaymentRefundId).IsRequired();
        builder
            .HasOne<PaymentRefund>()
            .WithMany()
            .HasForeignKey(e => e.PaymentRefundId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(e => e.CustomerInvoiceLineId).IsRequired();
        builder
            .HasOne<CustomerInvoiceLine>()
            .WithMany()
            .HasForeignKey(e => e.CustomerInvoiceLineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.Amount).IsRequired().HasPrecision(18, 4);
        builder
            .Property(e => e.ScopeLevel)
            .IsRequired()
            .HasDefaultValue(OperationalScopeLevel.Tenant);
    }
}
