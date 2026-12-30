using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>Count tenant API keys without exposing credentials or owner metadata.</summary>
public interface IActiveApiKeyCountReader
{
    Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct);
}

/// <summary>Count active tenant PATs across owners, independently of account pagination.</summary>
public interface IActivePersonalTokenCountReader
{
    Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct);
}

/// <summary>
/// Read standing credential usage at one expiry boundary. This is a preflight read,
/// not a reservation. A split host missing either source cannot certify a finite allowance.
/// </summary>
public sealed class TenantCredentialUsage(
    ICurrentUser currentUser,
    IActiveApiKeyCountReader? keys = null,
    IActivePersonalTokenCountReader? tokens = null
)
{
    public async Task<int?> ReadAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct)
    {
        if (
            tenantId == Guid.Empty
            || currentUser.TenantId != tenantId
            || keys is null
            || tokens is null
        )
            return null;

        var keyCount = await keys.CountActiveAsync(tenantId, nowUtc, ct);
        var tokenCount = await tokens.CountActiveAsync(tenantId, nowUtc, ct);
        if (keyCount < 0 || tokenCount < 0)
            return null;

        return (int)Math.Min(int.MaxValue, (long)keyCount + tokenCount);
    }

    /// <summary>Respect tighter counter limits and holds without counting the same usage twice.</summary>
    public static async Task<Error?> CheckAdditionalAsync(
        Guid tenantId,
        IFeatureChecker? features,
        TenantCredentialUsage? usage,
        IQuotaCounterService? counters,
        string exhaustedCode,
        CancellationToken ct
    )
    {
        if (features is null || tenantId == Guid.Empty)
            return Unavailable();

        var limit = await features.GetLimitAsync(tenantId, "Integrations.ApiKeys.MaxPerTenant", ct);
        if (limit < -1)
            return Unavailable();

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

        var active = usage is null ? null : await usage.ReadAsync(tenantId, DateTime.UtcNow, ct);
        if (active is null)
            return Unavailable();

        return (long)active.Value + reserved >= limit ? Exhausted(exhaustedCode) : null;
    }

    private static Error Exhausted(string code) =>
        Error.Validation(code, "The tenant API credential limit has been reached.");

    private static Error Unavailable() =>
        Error.ServiceUnavailable("ApiKey.QuotaUnavailable", "The API key limit could not be verified.");
}
