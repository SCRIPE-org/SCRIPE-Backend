using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BookingIdempotencyRecordConfiguration
    : IEntityTypeConfiguration<BookingIdempotencyRecord>
{
    /// <summary>
    /// Configures the database schema and unique idempotency index for <see cref="BookingIdempotencyRecord"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="BookingIdempotencyRecord"/>.</param>
    public void Configure(EntityTypeBuilder<BookingIdempotencyRecord> builder)
    {
        builder.ToTable("BookingIdempotencyRecords");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.OperationName).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Key).IsRequired().HasMaxLength(128);
        // D-09 / §5.4: unique (TenantId, OperationName, Key) — IdempotencyKey.ToStorageKey()'s triple.
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.OperationName,
                e.Key,
            })
            .IsUnique();

        builder.Property(e => e.IsSuccess).IsRequired();
        builder.Property(e => e.ValueJson);
        builder.Property(e => e.ValueTypeName).HasMaxLength(300);
        builder.Property(e => e.ErrorCode).HasMaxLength(100);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);
        builder.Property(e => e.ErrorType).HasMaxLength(50);
    }
}
