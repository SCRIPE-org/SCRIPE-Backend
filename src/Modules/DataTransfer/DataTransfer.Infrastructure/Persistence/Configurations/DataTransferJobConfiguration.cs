using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core entity configuration for <see cref="DataTransferJob"/> in schema <c>datatransfer</c>.
/// </summary>
public sealed class DataTransferJobConfiguration : IEntityTypeConfiguration<DataTransferJob>
{
    /// <summary>Configures columns, concurrency tokens, ignored domain events, and indexes.</summary>
    /// <param name="builder">Entity type builder for <see cref="DataTransferJob"/>.</param>
    public void Configure(EntityTypeBuilder<DataTransferJob> builder)
    {
        builder.ToTable("data_transfer_jobs", "datatransfer");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ImportMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OnboardingMode).HasMaxLength(48).IsRequired();
        builder.Property(x => x.FileFormat).HasMaxLength(16).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(300);
        builder.Property(x => x.QuotaResourceType).HasMaxLength(80);
        builder.Property(x => x.SourceBlobKey).HasMaxLength(500);
        builder.Property(x => x.RejectedBlobKey).HasMaxLength(500);
        builder.Property(x => x.ExportBlobKey).HasMaxLength(500);
        builder.Property(x => x.ActorSnapshotJson);
        builder.Property(x => x.MappingJson);
        builder.Property(x => x.SheetMappingsJson);
        builder.Property(x => x.ErrorSummary);
        builder.Property(x => x.TimeZoneId).HasMaxLength(100);
        builder.Property(x => x.ProcessedRows).HasDefaultValue(0);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new
        {
            x.TenantId,
            x.Status,
            x.CreatedAt,
        });
        builder.HasIndex(x => x.ExpiresAtUtc);
    }
}
