namespace Core.Application.Abstractions;

/// <summary>
/// Date/time abstraction for testability. Use instead of DateTime.Now/UtcNow.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>
    /// Current UTC date/time
    /// </summary>
    DateTime UtcNow { get; }

    /// <summary>
    /// Current local date/time
    /// </summary>
    DateTime Now { get; }

    /// <summary>
    /// Today's date (UTC)
    /// </summary>
    DateOnly Today => DateOnly.FromDateTime(UtcNow);
}

/// <summary>
/// Default implementation using system clock
/// </summary>
public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime Now => DateTime.Now;
}
