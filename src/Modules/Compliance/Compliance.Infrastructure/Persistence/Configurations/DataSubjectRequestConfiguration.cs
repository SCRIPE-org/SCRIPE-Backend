using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DataSubjectRequest records.
/// </summary>
public class DataSubjectRequestConfiguration : IEntityTypeConfiguration<DataSubjectRequest>
{
    public void Configure(EntityTypeBuilder<DataSubjectRequest> builder)
    {
        builder.Property(x => x.SubjectEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Resolution).HasMaxLength(1000);
        builder.Property(x => x.ExportFileUrl).HasMaxLength(500);
        builder.Property(x => x.RequesterNotes).HasMaxLength(1000);
        builder.Property(x => x.ExportDataJson); // unbounded — provider-default large-text column

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.Status);

        builder
            .HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
