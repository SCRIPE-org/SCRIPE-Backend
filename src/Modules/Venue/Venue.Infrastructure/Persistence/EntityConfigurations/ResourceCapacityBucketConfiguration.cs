using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ResourceCapacityBucketConfiguration : IEntityTypeConfiguration<ResourceCapacityBucket>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="ResourceCapacityBucket"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="ResourceCapacityBucket"/>.</param>
    public void Configure(EntityTypeBuilder<ResourceCapacityBucket> builder)
    {
        builder.ToTable("ResourceCapacityBuckets");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        builder
            .HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.BucketStartUtc).IsRequired();
        // Test/Security/Migration Matrix §5.4: the CAS target — unique (TenantId, ResourceId, BucketStartUtc).
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.ResourceId,
                e.BucketStartUtc,
            })
            .IsUnique();

        builder.Property(e => e.ConsumedQuantity).IsRequired();

        // Deliberately NOT configured as an EF `.IsConcurrencyToken()`. D-24 specifies the CAS
        // protocol as an explicit `UPDATE ... WHERE Version = @observed` returning rows-affected
        // (see IResourceCapacityBucketRepository.TryApplyDeltaAsync, via ExecuteUpdateAsync) —
        // driven entirely by application code, not by EF's own optimistic-concurrency exception
        // pipeline. Marking it a concurrency token here would make EF ALSO inject it into every
        // ordinary SaveChanges-based UPDATE's WHERE clause and throw DbUpdateConcurrencyException
        // on a mismatch, a second, redundant enforcement path the retry loop does not expect.
        builder.Property(e => e.Version).IsRequired();

        builder.Property(e => e.UpdatedAtUtc).IsRequired();
    }
}
