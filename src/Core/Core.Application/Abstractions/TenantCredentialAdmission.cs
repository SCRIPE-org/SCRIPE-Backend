using Core.Application.Common;
using Core.Domain.Abstractions;

namespace Core.Application.Abstractions;

/// <summary>
/// Coordinate API key and PAT writes through the configured tenant lock. Each handler invocation
/// owns a new guard. The outer receipt transaction, when present, owns the release after enlistment.
/// The lease limits overlap while valid. It cannot fence a writer that outlives the provider TTL.
/// </summary>
public sealed class TenantCredentialAdmission(IUnitOfWork unitOfWork) : IAsyncDisposable
{
    private IAsyncDisposable? _lease;

    public ValueTask DisposeAsync() =>
        Interlocked.Exchange(ref _lease, null)?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>Respect tighter counter limits and holds without counting the same usage twice.</summary>
    public async Task<Error?> CheckAdditionalAsync(
        Guid tenantId,
        IFeatureChecker? features,
        TenantCredentialUsage? usage,
        IQuotaCounterService? counters,
        string exhaustedCode,
        DateTime? previousExpiryUtc,
        CancellationToken ct
    )
    {
        if (features is null || tenantId == Guid.Empty)
            return Unavailable();

        var limit = await features.GetLimitAsync(tenantId, "Integrations.ApiKeys.MaxPerTenant", ct);
        if (limit < -1)
            return Unavailable();

        // A counter may impose a narrower limit even when the edition has no cap.
        if (limit == -1 && counters is null)
            return null;

        if (usage is null)
            return Unavailable();

        _lease = await usage.AcquireAsync(tenantId, ct);
        if (_lease is null)
            return Unavailable();

        if (unitOfWork.HasActiveTransaction)
        {
            if (!unitOfWork.TryDeferDisposalUntilTransactionEnd(_lease))
                return Unavailable();
            _lease = null;
        }

        // An active PAT may expire while waiting. Decide under the same lock as issuance.
        var nowUtc = DateTime.UtcNow;
        if (previousExpiryUtc > nowUtc)
            return null;

        var snapshot = counters is null
            ? null
            : await counters.GetQuotaStatusAsync(tenantId, QuotaResourceTypes.ApiKey, ct);
        if (snapshot is { IsLookupFailure: true })
            return Unavailable();

        var reserved = 0;
        if (snapshot is { IsEnforced: true })
        {
            if (snapshot.MaxLimit < -1 || snapshot.Used < 0 || snapshot.Reserved < 0)
                return Unavailable();

            if (snapshot.MaxLimit >= 0)
                limit = limit < 0 ? snapshot.MaxLimit : Math.Min(limit, snapshot.MaxLimit);
            // Used and local RemainingSlots can lag natural expiry. Both stores below are
            // authoritative for active credentials. Never recycle a hold or a pooled slot.
            if (snapshot.PoolMax is int poolMax && poolMax >= 0)
            {
                if (snapshot.PoolUsage is not int pooled || pooled < 0)
                    return Unavailable();
                if (pooled >= poolMax)
                    return Exhausted(exhaustedCode);
            }
            var localLimitReached =
                snapshot.MaxLimit >= 0 && (long)snapshot.Used + snapshot.Reserved >= snapshot.MaxLimit;
            if (snapshot.RemainingSlots <= 0 && !localLimitReached)
                return Exhausted(exhaustedCode);

            reserved = snapshot.Reserved;
        }

        if (limit == -1)
            return null;
        if (reserved >= limit)
            return Exhausted(exhaustedCode);

        var active = await usage.ReadAsync(tenantId, nowUtc, ct);
        if (active is null)
            return Unavailable();

        return (long)active.Value + reserved >= limit ? Exhausted(exhaustedCode) : null;
    }

    private static Error Exhausted(string code) =>
        Error.Validation(code, "The tenant API credential limit has been reached.");

    private static Error Unavailable() =>
        Error.ServiceUnavailable("ApiKey.QuotaUnavailable", "The API key limit could not be verified.");
}
