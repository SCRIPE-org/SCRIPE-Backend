
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AnalyticsReportPreference records.
/// </summary>
public class AnalyticsReportPreferenceConfiguration : IEntityTypeConfiguration<AnalyticsReportPreference>
{
    public void Configure(EntityTypeBuilder<AnalyticsReportPreference> builder)
    {
        builder.ToTable("AnalyticsReportPreferences");
        builder.HasKey(p => p.Id);

        // One preference per admin
        builder.HasIndex(p => p.AdminId).IsUnique();
        builder.HasIndex(p => p.Cadence);
        builder.HasIndex(p => p.IsDeleted);

        builder.Property(p => p.Email).HasMaxLength(256);
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        builder.Property(p => p.Cadence).HasConversion<string>().HasMaxLength(20);
    }
}