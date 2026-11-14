using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

public sealed class DataTransferJobConfiguration : IEntityTypeConfiguration<DataTransferJob>
{
    public void Configure(EntityTypeBuilder<DataTransferJob> builder)
    {
        builder.ToTable("data_transfer_jobs", "datatransfer");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ImportMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OnboardingMode).HasMaxLength(48).IsRequired();
        builder.Property(x => x.FileFormat).HasMaxLength(16).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(300);
        builder.Property(x => x.QuotaResourceType).HasMaxLength(80);
        builder.Property(x => x.SourceBlobKey).HasMaxLength(500);
        builder.Property(x => x.RejectedBlobKey).HasMaxLength(500);
        builder.Property(x => x.ExportBlobKey).HasMaxLength(500);
        builder.Property(x => x.ActorSnapshotJson).HasMaxLength(8000);
        builder.Property(x => x.MappingJson).HasMaxLength(16000);
        builder.Property(x => x.SheetMappingsJson).HasMaxLength(16000);
        builder.Property(x => x.ErrorSummary).HasMaxLength(2000);
        builder.Property(x => x.TimeZoneId).HasMaxLength(100);
        builder.Property(x => x.ProcessedRows).HasDefaultValue(0);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
        builder.HasIndex(x => x.ExpiresAtUtc);
    }
}
