namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents the combined health status of core infrastructure backing stores.
/// </summary>
public sealed record InfrastructureHealthDto
{
    /// <summary>Gets the relational database health probe result.</summary>
    public DatabaseHealthDto Database { get; init; } = default!;

    /// <summary>Gets the Redis cache health probe result.</summary>
    public RedisHealthDto Redis { get; init; } = default!;
}
