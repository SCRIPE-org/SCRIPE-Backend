
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Invoice records.
/// </summary>
public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.Property(i => i.SequenceNumber).ValueGeneratedOnAdd(); // DB auto-increment
        builder.Property(i => i.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.SubTotal).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(i => i.DiscountAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(i => i.TaxAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(i => i.Total).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(i => i.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.StripeInvoiceId).HasMaxLength(255);
        builder.Property(i => i.StripePaymentIntentId).HasMaxLength(255);
        builder.Property(i => i.PdfUrl).HasMaxLength(500);
        builder.Property(i => i.Notes).HasMaxLength(1000);

        builder.HasIndex(i => i.TenantId);
        builder.HasIndex(i => i.SubscriptionId);
        builder.HasIndex(i => i.InvoiceNumber).IsUnique();
        builder.HasIndex(i => i.StripeInvoiceId);
        builder.HasIndex(i => i.Status);
        builder.HasIndex(i => i.IsDeleted);

        // FK: Invoice → Subscription (optional, Restrict to avoid cascade chain)
        builder
            .HasOne(i => i.Subscription)
            .WithMany()
            .HasForeignKey(i => i.SubscriptionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(i => i.LineItems)
            .WithOne(li => li.Invoice)
            .HasForeignKey(li => li.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(i => i.Transactions)
            .WithOne(t => t.Invoice!)
            .HasForeignKey(t => t.InvoiceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}