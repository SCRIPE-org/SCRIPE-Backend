using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for ComplianceReport records.
/// </summary>
public class ComplianceReportConfiguration : IEntityTypeConfiguration<ComplianceReport>
{
    public void Configure(EntityTypeBuilder<ComplianceReport> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(x => x.ReportType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.FileUrl).HasMaxLength(500);
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
