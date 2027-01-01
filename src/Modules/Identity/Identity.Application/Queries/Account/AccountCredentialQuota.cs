using Core.Application.Abstractions;
using Identity.Application.Services;

namespace Identity.Application.Queries.Account;

/// <summary>Read-only tenant capacity. Issuance rechecks under its own lock.</summary>
internal sealed record AccountCredentialQuota(int Active, int Limit, int? Remaining)
{
    internal static async Task<AccountCredentialQuota?> ReadAsync(
        ICurrentUser actor,
        Guid tenantId,
        IFeatureChecker? features,
        TenantCredentialUsage? usage,
        IQuotaCounterService? counters,
        DateTime nowUtc,
        CancellationToken ct,
        IReadOnlyDictionary<string, QuotaStatusSnapshot>? batch = null
    )
    {
        if (
            tenantId == Guid.Empty
            || actor.TenantId != tenantId
            || AccountPrincipalContextResolver.IsScopedSession(actor)
            || features is not ITenantCredentialLimitSource source
            || usage is null
        )
            return null;

        try
        {
            var grant = await source.GetCredentialLimitAsync(tenantId, ct);
            ct.ThrowIfCancellationRequested();
            if (grant is not int limit || limit < -1)
                return null;

            QuotaStatusSnapshot? snapshot = null;
            if (batch is not null)
                batch.TryGetValue(QuotaResourceTypes.ApiKey, out snapshot);
            else if (counters is not null)
                snapshot = await counters.GetQuotaStatusAsync(tenantId, QuotaResourceTypes.ApiKey, ct);

            ct.ThrowIfCancellationRequested();
            if (snapshot is { IsLookupFailure: true })
                return null;

            var reserved = 0;
            if (snapshot is { IsEnforced: true })
            {
                // A tenant account cannot report the capacity of a cross-tenant pool.
                if (snapshot is { PoolMax: >= 0 } or { MaxLimit: < -1 } or { Used: < 0 } or { Reserved: < 0 })
                    return null;
                if (snapshot.MaxLimit >= 0)
                    limit = limit < 0 ? snapshot.MaxLimit : Math.Min(limit, snapshot.MaxLimit);
                reserved = snapshot.Reserved;
                // Ignore a stale local count after expiry, but never infer availability from an
                // unexplained denial by the counter.
                if (snapshot.RemainingSlots <= 0 &&
                    (snapshot.MaxLimit < 0 || (long)snapshot.Used + reserved < snapshot.MaxLimit))
                    return null;
            }

            var active = await usage.ReadAsync(tenantId, nowUtc, ct);
            ct.ThrowIfCancellationRequested();
            if (active is not int count)
                return null;

            int? remaining = limit == -1 ? null : (int)Math.Max(0L, (long)limit - count - reserved);
            return new AccountCredentialQuota(count, limit, remaining);
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
            ct.ThrowIfCancellationRequested();
            return null;
        }
    }

    // The usage providers may live in separate stores. Preserve the rest of the account
    // on an unavailable store, while propagating cancellation and programming errors.
    internal static bool IsReadFailure(Exception error) =>
        error is System.Data.Common.DbException or TimeoutException or System.Net.Http.HttpRequestException;
}
