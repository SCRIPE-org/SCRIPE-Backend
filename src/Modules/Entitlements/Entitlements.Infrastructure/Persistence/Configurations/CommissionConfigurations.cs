
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for CommissionLedgerEntry records.
/// </summary>
public sealed class CommissionLedgerEntryConfiguration : IEntityTypeConfiguration<CommissionLedgerEntry>
{
    public void Configure(EntityTypeBuilder<CommissionLedgerEntry> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.GatewayTransactionId).HasMaxLength(200).IsRequired();

        builder.Property(e => e.GrossAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(e => e.CommissionRate).HasPrecision(5, 4).IsRequired(); // e.g. 0.1000 = 10%

        builder.Property(e => e.CommissionAmount).HasPrecision(18, 4).IsRequired();

        builder.Property(e => e.Currency)
            .HasConversion<string>().HasMaxLength(10).IsRequired();

        builder.Property(e => e.Gateway)
            .HasConversion<string>().HasMaxLength(30).IsRequired();

        builder.Property(e => e.Status)
            .HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(e => e.Notes).HasMaxLength(500);

        // Indexes for job queries
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => e.GatewayTransactionId).IsUnique();
        builder.HasIndex(e => e.CommissionInvoiceId);
        builder.HasIndex(e => e.Status);
    }
}

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for CommissionInvoice records.
/// </summary>
public sealed class CommissionInvoiceConfiguration : IEntityTypeConfiguration<CommissionInvoice>
{
    public void Configure(EntityTypeBuilder<CommissionInvoice> builder)
    {
        builder.HasKey(i => i.Id);

        builder.Property(i => i.TenantId).IsRequired();

        builder.Property(i => i.InvoiceNumber)
            .HasMaxLength(30).IsRequired();

        builder.Property(i => i.SequenceNumber).IsRequired();

        builder.Property(i => i.TotalCommission).HasPrecision(18, 4).IsRequired();

        builder.Property(i => i.Currency)
            .HasConversion<string>().HasMaxLength(10).IsRequired();

        builder.Property(i => i.Status)
            .HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(i => i.Trigger)
            .HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(i => i.ChargeGateway)
            .HasConversion<string>().HasMaxLength(30);

        builder.Property(i => i.ChargeGatewayTxId).HasMaxLength(200);
        builder.Property(i => i.LastChargeFailureReason).HasMaxLength(200);
        builder.Property(i => i.ConcurrencyStamp).IsConcurrencyToken();

        // One-to-many: CommissionInvoice → CommissionLedgerEntries
        builder.HasMany(i => i.LedgerEntries)
            .WithOne(e => e.CommissionInvoice)
            .HasForeignKey(e => e.CommissionInvoiceId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(i => i.InvoiceNumber).IsUnique();
        builder.HasIndex(i => new { i.TenantId, i.Status });
        builder.HasIndex(i => new { i.Status, i.NextRetryAt });
    }
}

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for GatewayPriceMapping records.
/// </summary>
public sealed class GatewayPriceMappingConfiguration : IEntityTypeConfiguration<GatewayPriceMapping>
{
    public void Configure(EntityTypeBuilder<GatewayPriceMapping> builder)
    {
        builder.HasKey(m => m.Id);

        builder.Property(m => m.EditionPriceId).IsRequired();
        builder.Property(m => m.GatewayProductId).HasMaxLength(200).IsRequired();
        builder.Property(m => m.GatewayPlanId).HasMaxLength(200).IsRequired();
        builder.Property(m => m.GatewayMetadata).HasMaxLength(500);

        builder.Property(m => m.Gateway)
            .HasConversion<string>().HasMaxLength(30).IsRequired();

        // Unique active mapping per edition price + gateway.
        // No HasFilter here: a hand-written filter string is copied verbatim into every
        // provider's migration (EF Core does not translate it per-dialect), so a single
        // string can't be both valid SQL Server bracket-free syntax and a valid PostgreSQL
        // boolean-literal comparison against the post-DatabaseConventions column name.
        // The real provider-specific filter is layered on in
        // EntitlementsDbContext.ApplyProviderSpecificIndexFilters.
        builder.HasIndex(m => new { m.EditionPriceId, m.Gateway })
            .IsUnique();

        builder.HasIndex(m => m.GatewayProductId);
        builder.HasIndex(m => m.GatewayPlanId);

        // FK: EditionPrice
        builder.HasOne(m => m.EditionPrice)
            .WithMany()
            .HasForeignKey(m => m.EditionPriceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
