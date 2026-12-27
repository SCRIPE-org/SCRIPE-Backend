namespace Core.Application.Abstractions;

/// <summary>
/// Monotonic revision stamp service keyed by <c>(tenantId, userId)</c> for operational scope grants.
/// Included in <see cref="Core.Application.Behaviors.CachingBehavior{TRequest,TResponse}"/> cache keys
/// and bumped whenever an operational scope grant is created or revoked.
/// </summary>
public interface IOperationalScopeCacheStampService
{
    /// <summary>
    /// Returns the current revision token for <paramref name="userId"/> within <paramref name="tenantId"/>.
    /// </summary>
    Task<long> GetStampAsync(Guid? userId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Monotonically advances the revision token for <paramref name="userId"/> within <paramref name="tenantId"/>.
    /// </summary>
    Task BumpAsync(Guid userId, Guid tenantId, CancellationToken ct = default);
}
