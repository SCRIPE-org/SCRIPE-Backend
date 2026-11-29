using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class CustomerInvoiceLineConfiguration : IEntityTypeConfiguration<CustomerInvoiceLine>
{
    public void Configure(EntityTypeBuilder<CustomerInvoiceLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.InvoiceId,
            e.SortOrder,
        });
        builder.HasIndex(e => new { e.TenantId, e.PriceSnapshotLineId });

        builder.Property(e => e.InvoiceId).IsRequired();
        builder
            .HasOne<CustomerInvoice>()
            .WithMany()
            .HasForeignKey(e => e.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(e => e.Description).IsRequired().HasMaxLength(500);
        builder.Property(e => e.LineType).IsRequired();
        builder.Property(e => e.Quantity).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.UnitAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.DiscountAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TotalAmount).IsRequired().HasPrecision(18, 4);
    }
}
