
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for PlatformLead records.
/// </summary>
public class PlatformLeadConfiguration : IEntityTypeConfiguration<PlatformLead>
{
    public void Configure(EntityTypeBuilder<PlatformLead> builder)
    {
        builder.ToTable("PlatformLeads");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.CompanyName).IsRequired().HasMaxLength(200);
        builder.Property(l => l.ContactName).IsRequired().HasMaxLength(200);
        builder.Property(l => l.Email).IsRequired().HasMaxLength(320);
        builder.Property(l => l.Phone).HasMaxLength(50);
        builder.Property(l => l.EditionKey).HasMaxLength(100);
        builder.Property(l => l.Message).HasMaxLength(4000);
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.ConvertedToTenantId).HasMaxLength(200);
        builder.Property(l => l.Notes).HasMaxLength(4000);

        // ── Discovery Intelligence ──
        builder.Property(l => l.BusinessType).HasMaxLength(100);
        builder.Property(l => l.TeamSize).HasMaxLength(50);
        builder.Property(l => l.PrimaryPriority).HasMaxLength(100);

        // ── Relationships ──
        builder.HasOne(l => l.ParentLead)
            .WithMany()
            .HasForeignKey(l => l.ParentLeadId)
            .OnDelete(DeleteBehavior.Restrict);

        // ── Indexes ──
        builder.HasIndex(l => l.Email);
        builder.HasIndex(l => l.Status);
        builder.HasIndex(l => l.RequestedAt);
        // Composite index for deduplication query performance
        builder.HasIndex(l => new { l.Email, l.CompanyName, l.RequestedAt });
    }
}
