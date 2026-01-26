namespace Core.Application.Abstractions;

/// <summary>
/// Date/time abstraction for testability. Use instead of DateTime.Now/UtcNow.
/// </summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
    DateTime Now { get; }
    DateOnly Today => DateOnly.FromDateTime(UtcNow);
}
