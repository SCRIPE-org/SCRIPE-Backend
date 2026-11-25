namespace Core.Application.Behaviors;

/// <summary>
/// Wrapper to handle value types and null responses in cache serialization.
/// </summary>
internal sealed class CacheWrapper<T>
{
    public T Value { get; set; } = default!;
}
