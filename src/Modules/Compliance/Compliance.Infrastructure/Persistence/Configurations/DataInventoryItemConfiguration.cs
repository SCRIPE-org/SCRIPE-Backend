using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DataInventoryItem records.
/// </summary>
public class DataInventoryItemConfiguration : IEntityTypeConfiguration<DataInventoryItem>
{
    public void Configure(EntityTypeBuilder<DataInventoryItem> builder)
    {
        builder.Property(x => x.TenantId);
        builder.Property(x => x.ModuleName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FieldName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.Property(x => x.DataCategory).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LegalBasis).HasMaxLength(100).IsRequired();

        // Tenant-aware unique constraint: same field can exist across tenants,
        // but cannot be duplicated within a single tenant (or within global entries).
        builder
            .HasIndex(x => new
            {
                x.TenantId,
                x.ModuleName,
                x.EntityName,
                x.FieldName,
            })
            .IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}
