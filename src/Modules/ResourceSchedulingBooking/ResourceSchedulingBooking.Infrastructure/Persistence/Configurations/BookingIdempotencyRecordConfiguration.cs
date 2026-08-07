using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Configurations;

public class BookingIdempotencyRecordConfiguration : IEntityTypeConfiguration<BookingIdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<BookingIdempotencyRecord> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.OperationName).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Key).IsRequired().HasMaxLength(128);
        // D-09 / §5.4: unique (TenantId, OperationName, Key) — IdempotencyKey.ToStorageKey()'s triple.
        builder.HasIndex(e => new { e.TenantId, e.OperationName, e.Key }).IsUnique();

        builder.Property(e => e.IsSuccess).IsRequired();
        builder.Property(e => e.ValueJson);
        builder.Property(e => e.ValueTypeName).HasMaxLength(300);
        builder.Property(e => e.ErrorCode).HasMaxLength(100);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);
        builder.Property(e => e.ErrorType).HasMaxLength(50);
    }
}
