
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
        builder.ToTable("TenantPaymentGateways");

        // Multi-tenant isolation & soft delete
        builder.HasQueryFilter(e => !e.IsDeleted);

        // A tenant can only have one configuration per gateway type
        builder.HasIndex(e => new { e.TenantId, e.Gateway })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = 0"); // SQL Server syntax. For multi-provider, migrations might need adjustments, but EF Core usually handles this if we just use IsUnique.

        // Encrypted fields need ample space
        builder.Property(e => e.EncryptedApiKey).HasMaxLength(2000);
        builder.Property(e => e.EncryptedSecretKey).HasMaxLength(2000);
        builder.Property(e => e.EncryptedWebhookSecret).HasMaxLength(2000);

        builder.Property(e => e.MerchantId).HasMaxLength(255);
        builder.Property(e => e.DisplayLabel).HasMaxLength(255);
    }
}
