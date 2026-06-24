
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the OperationalAlert entity.
/// </summary>
public class OperationalAlertConfiguration : IEntityTypeConfiguration<OperationalAlert>
{
    public void Configure(EntityTypeBuilder<OperationalAlert> builder)
    {
        builder.ToTable("OperationalAlerts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Type).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Title).IsRequired().HasMaxLength(300);
        builder.Property(a => a.Detail).HasMaxLength(2000);
        builder.Property(a => a.RecommendedAction).HasMaxLength(1000);
        builder.Property(a => a.PayloadJson); // nvarchar(max) — no MaxLength constraint
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.ResolvedBy).HasMaxLength(256);

        // ── Indexes ──
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => a.Type);
        builder.HasIndex(a => a.Severity);
        builder.HasIndex(a => a.CreatedAt);
    }
}
