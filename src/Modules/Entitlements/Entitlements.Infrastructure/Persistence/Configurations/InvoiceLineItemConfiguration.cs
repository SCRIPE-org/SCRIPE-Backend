using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for InvoiceLineItem records.
/// </summary>
public class InvoiceLineItemConfiguration : IEntityTypeConfiguration<InvoiceLineItem>
{
    public void Configure(EntityTypeBuilder<InvoiceLineItem> builder)
    {
        builder.HasKey(li => li.Id);

        builder.Property(li => li.Description).IsRequired().HasMaxLength(500);
        builder.Property(li => li.UnitPrice).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(li => li.Total).HasPrecision(18, 2).HasColumnType("decimal(18,2)");

        builder.HasIndex(li => li.InvoiceId);
        builder.HasIndex(li => li.TenantId).HasDatabaseName("IX_inv_line_items_tenant_id");
        builder.HasIndex(li => li.IsDeleted);
    }
}
