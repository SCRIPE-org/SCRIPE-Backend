namespace Core.Application.Abstractions;

/// <summary>
/// Evaluates whether an incoming HTTP <c>Origin</c> represents an active, verified custom
/// tenant domain owned by an active, non-deleted, non-suspended tenant, using bounded caching
/// and explicit eviction on tenant or domain status changes (<c>GAP-02</c>).
/// </summary>
public interface IVerifiedOriginEvaluator
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="origin"/> matches a verified, active
    /// custom tenant domain under strict HTTPS and reserved-host exclusions.
    /// </summary>
    /// <param name="origin">The raw HTTP <c>Origin</c> header value.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<bool> IsVerifiedOriginAsync(string? origin, CancellationToken ct = default);

    /// <summary>
    /// Evicts any cached evaluation entry for a specific custom domain or origin host.
    /// </summary>
    /// <param name="domain">The normalized domain host or origin URL.</param>
    /// <param name="ct">Cancellation token.</param>
    Task EvictDomainAsync(string? domain, CancellationToken ct = default);

    /// <summary>
    /// Evicts cached evaluation entries for all domains belonging to <paramref name="tenantId"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier whose domains changed state.</param>
    /// <param name="ct">Cancellation token.</param>
    Task EvictTenantDomainsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Rotates the verification cache generation so all previously cached origin decisions expire
    /// immediately (used after cascade or bulk soft-delete mutations).
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    Task EvictAllAsync(CancellationToken ct = default);
}
