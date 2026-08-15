
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPaymentGateway records.
/// </summary>
public class TenantPaymentGatewayConfiguration : IEntityTypeConfiguration<TenantPaymentGateway>
{
    public void Configure(EntityTypeBuilder<TenantPaymentGateway> builder)
    {
        builder.HasKey(e => e.Id);

        // Multi-tenant isolation & soft delete
        builder.HasQueryFilter(e => !e.IsDeleted);

        // A tenant can only have one non-deleted configuration per gateway type.
        // No HasFilter here: the previous "\"IsDeleted\" = 0" string was copied verbatim
        // into every provider's migration and referenced the wrong column identifier for
        // Postgres/Oracle (DatabaseConventions renames IsDeleted to is_deleted / ISDELETED)
        // plus an integer literal that Postgres's native boolean column rejects. The real
        // provider-specific filter is layered on in
        // EntitlementsDbContext.ApplyProviderSpecificIndexFilters.
        builder.HasIndex(e => new { e.TenantId, e.Gateway })
            .IsUnique();

        // Encrypted fields need ample space
        builder.Property(e => e.EncryptedApiKey).HasMaxLength(2000);
        builder.Property(e => e.EncryptedSecretKey).HasMaxLength(2000);
        builder.Property(e => e.EncryptedWebhookSecret).HasMaxLength(2000);

        builder.Property(e => e.MerchantId).HasMaxLength(255);
        builder.Property(e => e.DisplayLabel).HasMaxLength(255);
    }
}
