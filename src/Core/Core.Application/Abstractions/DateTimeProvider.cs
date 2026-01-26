namespace Core.Application.Abstractions;

/// <summary>
/// Default implementation using system clock
/// </summary>
public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime Now => DateTime.Now;
}
