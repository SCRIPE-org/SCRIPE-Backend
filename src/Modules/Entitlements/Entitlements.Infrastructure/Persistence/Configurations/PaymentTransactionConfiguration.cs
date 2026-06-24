
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for PaymentTransaction records.
/// </summary>
public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Gateway).HasConversion<string>().HasMaxLength(50);
        builder.Property(t => t.GatewayTransactionId).HasMaxLength(255);
        builder.Property(t => t.GatewayCustomerId).HasMaxLength(255);
        builder.Property(t => t.Amount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(t => t.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(t => t.FailureReason).HasMaxLength(1000);
        builder.Property(t => t.GatewayResponse).HasMaxLength(4000);

        // InvoiceId is OPTIONAL — standalone events (payment_intent.succeeded,
        // charge.refunded) create audit transactions before an Invoice exists.
        builder.Property(t => t.InvoiceId).IsRequired(false);

        builder.HasIndex(t => t.InvoiceId);
        builder.HasIndex(t => t.TenantId);
        builder.HasIndex(t => t.GatewayTransactionId).IsUnique();
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.IsDeleted);
    }
}
