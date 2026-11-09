using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Core.Infrastructure.Database.Converters;

/// <summary>
/// ValueConverter for DateTime that ensures all stored/retrieved DateTimes have DateTimeKind.Utc.
/// Prevents PostgreSQL / Npgsql from rejecting DateTimeKind.Unspecified timestamps
/// and guarantees that values read back from SQL Server (datetime2) and Oracle (TIMESTAMP) retain DateTimeKind.Utc.
/// </summary>
public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            toDb =>
                toDb.Kind == DateTimeKind.Utc ? toDb : DateTime.SpecifyKind(toDb, DateTimeKind.Utc),
            fromDb => DateTime.SpecifyKind(fromDb, DateTimeKind.Utc)
        ) { }
}

/// <summary>
/// ValueConverter for nullable DateTime? that ensures all stored/retrieved DateTimes have DateTimeKind.Utc.
/// </summary>
public sealed class NullableUtcDateTimeConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeConverter()
        : base(
            toDb =>
                toDb.HasValue
                    ? (
                        toDb.Value.Kind == DateTimeKind.Utc
                            ? toDb.Value
                            : DateTime.SpecifyKind(toDb.Value, DateTimeKind.Utc)
                    )
                    : toDb,
            fromDb =>
                fromDb.HasValue ? DateTime.SpecifyKind(fromDb.Value, DateTimeKind.Utc) : fromDb
        ) { }
}
