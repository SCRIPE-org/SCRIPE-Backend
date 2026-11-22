using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for EditionPrice records.
/// </summary>
public class EditionPriceConfiguration : IEntityTypeConfiguration<EditionPrice>
{
    public void Configure(EntityTypeBuilder<EditionPrice> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Amount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");

        // Composite unique: one price per edition per currency per billing cycle
        builder
            .HasIndex(p => new
            {
                p.EditionId,
                p.Currency,
                p.BillingCycle,
            })
            .IsUnique();
        builder.HasIndex(p => p.EditionId);
        builder.HasIndex(p => p.IsDeleted);
    }
}
