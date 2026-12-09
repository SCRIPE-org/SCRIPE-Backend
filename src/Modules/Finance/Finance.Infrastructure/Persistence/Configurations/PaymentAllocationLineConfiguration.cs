using Core.Domain.Enums;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for <see cref="PaymentAllocationLine"/> in the database.
/// </summary>
public sealed class PaymentAllocationLineConfiguration
    : IEntityTypeConfiguration<PaymentAllocationLine>
{
    public void Configure(EntityTypeBuilder<PaymentAllocationLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PaymentAllocationId,
                e.CustomerInvoiceLineId,
            })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.CustomerInvoiceLineId });
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new { e.TenantId, e.FacilityResourceProfileId });

        builder.Property(e => e.PaymentAllocationId).IsRequired();
        builder
            .HasOne<PaymentAllocation>()
            .WithMany()
            .HasForeignKey(e => e.PaymentAllocationId)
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
