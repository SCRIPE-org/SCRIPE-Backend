using Core.Application.Abstractions;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cache-backed <see cref="ITwoFactorPendingTicketService"/>: 5-minute TTL, single use, account-bound,
/// attempt-capped. Tokens are 32 random bytes (base64url); only the SHA-256 digest is used as cache key.
/// </summary>
public sealed class TwoFactorPendingTicketService : ITwoFactorPendingTicketService
{
    private const string KeyPrefix = "auth:2fa-pending:";
    private const string ConsumedPrefix = "auth:2fa-pending-used:";
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private readonly ICacheService _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="TwoFactorPendingTicketService"/>.
    /// </summary>
    public TwoFactorPendingTicketService(ICacheService cache)
    {
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<string> IssueAsync(
        Guid adminId,
        string source,
        bool staySignedIn = false,
        CancellationToken ct = default
    )
    {
        var token = OpaqueTokenHelper.NewToken();
        await _cache.SetAsync(
            KeyPrefix + OpaqueTokenHelper.Hash(token),
            new TwoFactorPendingTicket(adminId, source, staySignedIn, 0),
            Ttl,
            ct
        );
        return token;
    }

    /// <inheritdoc />
    public async Task<string> IssueForCustomerAccountAsync(
        Guid userId,
        string source,
        bool staySignedIn = false,
        CancellationToken ct = default
    )
    {
        var token = OpaqueTokenHelper.NewToken();
        await _cache.SetAsync(
            KeyPrefix + OpaqueTokenHelper.Hash(token),
            new TwoFactorPendingTicket(Guid.Empty, source, staySignedIn, 0, userId),
            Ttl,
            ct
        );
        return token;
    }

    /// <inheritdoc />
    public async Task<TwoFactorPendingTicket?> PeekAsync(
        string token,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;
        var ticket = await _cache.GetAsync<TwoFactorPendingTicket>(
            KeyPrefix + OpaqueTokenHelper.Hash(token),
            ct
        );
        return ticket is { Attempts: < MaxAttempts } ? ticket : null;
    }

    /// <inheritdoc />
    public Task BindReturnContextAsync(
        string token,
        string? returnOrigin,
        string? returnPath,
        CancellationToken ct = default
    ) => BindReturnContextAsync(token, returnOrigin, returnPath, browserBindingHash: null, ct);

    /// <inheritdoc />
    public async Task BindReturnContextAsync(
        string token,
        string? returnOrigin,
        string? returnPath,
        string? browserBindingHash,
        CancellationToken ct = default
    )
    {
        if (
            string.IsNullOrWhiteSpace(token)
            || (
                string.IsNullOrWhiteSpace(returnOrigin)
                && string.IsNullOrWhiteSpace(browserBindingHash)
            )
        )
        {
            return;
        }

        var key = KeyPrefix + OpaqueTokenHelper.Hash(token);
        var ticket = await _cache.GetAsync<TwoFactorPendingTicket>(key, ct);
        if (ticket is null || ticket.Attempts >= MaxAttempts)
            return;

        await _cache.SetAsync(
            key,
            ticket with
            {
                ReturnOrigin = string.IsNullOrWhiteSpace(returnOrigin)
                    ? ticket.ReturnOrigin
                    : returnOrigin.Trim(),
                ReturnPath = string.IsNullOrWhiteSpace(returnPath)
                    ? ticket.ReturnPath
                    : returnPath.Trim(),
                BrowserBindingHash = string.IsNullOrWhiteSpace(browserBindingHash)
                    ? ticket.BrowserBindingHash
                    : browserBindingHash.Trim(),
            },
            Ttl,
            ct
        );
    }

    /// <inheritdoc />
    public async Task RecordFailureAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;
        var key = KeyPrefix + OpaqueTokenHelper.Hash(token);
        var ticket = await _cache.GetAsync<TwoFactorPendingTicket>(key, ct);
        if (ticket is null)
            return;

        var attempts = ticket.Attempts + 1;
        if (attempts >= MaxAttempts)
        {
            await _cache.RemoveAsync(key, ct);
            return;
        }

        await _cache.SetAsync(key, ticket with { Attempts = attempts }, Ttl, ct);
    }

    /// <inheritdoc />
    public async Task<TwoFactorPendingTicket?> ConsumeAsync(
        string token,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var hash = OpaqueTokenHelper.Hash(token);
        var key = KeyPrefix + hash;
        var ticket = await _cache.GetAsync<TwoFactorPendingTicket>(key, ct);
        if (ticket is null)
            return null;

        // Atomic claim: exactly one concurrent caller wins the right to redeem the ticket.
        var claimed = await _cache.TryAddAsync(
            ConsumedPrefix + hash,
            new ConsumedMarker(),
            Ttl,
            ct
        );
        await _cache.RemoveAsync(key, ct);
        return claimed ? ticket : null;
    }

    private sealed class ConsumedMarker
    {
        public bool Used { get; set; } = true;
    }
}
