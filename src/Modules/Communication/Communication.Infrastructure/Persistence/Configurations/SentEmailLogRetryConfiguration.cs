using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Communication.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps Communication's private retry-worker lease state without adding retry policy to the Core
/// email contract. The concurrency token fences stale workers after an expired claim is replaced.
/// </summary>
public sealed class SentEmailLogRetryConfiguration : IEntityTypeConfiguration<SentEmailLog>
{
    public void Configure(EntityTypeBuilder<SentEmailLog> builder)
    {
        builder.Property<DateTime?>("RetryClaimedAt").IsConcurrencyToken();
        builder
            .HasIndex("Status", "RetryClaimedAt", "CreatedAt", "Id")
            .HasDatabaseName("IX_CommEmail_RetryLease");
    }
}
