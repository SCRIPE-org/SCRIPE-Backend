using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CRM.Domain.Entities;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmIdempotencyReceipt"/>.
/// </summary>
public class CrmIdempotencyReceiptConfiguration : IEntityTypeConfiguration<CrmIdempotencyReceipt>
{
    public void Configure(EntityTypeBuilder<CrmIdempotencyReceipt> builder)
    {
        builder.ToTable("crm_idempotency_receipts");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.OperationKey, e.IdempotencyKeyHash }).IsUnique();

        builder.Property(e => e.OperationKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.IdempotencyKeyHash)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(e => e.PayloadHash)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(e => e.ResponsePayloadJson)
            .IsRequired()
            .HasMaxLength(64000);

        builder.Property(e => e.ExpiresAtUtc)
            .IsRequired();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
