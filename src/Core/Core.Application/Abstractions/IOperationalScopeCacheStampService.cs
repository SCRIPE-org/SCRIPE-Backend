namespace Core.Application.Abstractions;

/// <summary>
/// Monotonic revision stamp service keyed by <c>(tenantId, adminId)</c> for operational scope grants.
/// Included in <see cref="Core.Application.Behaviors.CachingBehavior{TRequest,TResponse}"/> cache keys
/// and bumped whenever an operational scope grant is created or revoked.
/// </summary>
public interface IOperationalScopeCacheStampService
{
    /// <summary>
    /// Returns the current revision token for <paramref name="adminId"/> within <paramref name="tenantId"/>.
    /// </summary>
    Task<long> GetStampAsync(Guid? adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Monotonically advances the revision token for <paramref name="adminId"/> within <paramref name="tenantId"/>.
    /// </summary>
    Task BumpAsync(Guid adminId, Guid tenantId, CancellationToken ct = default);
}
