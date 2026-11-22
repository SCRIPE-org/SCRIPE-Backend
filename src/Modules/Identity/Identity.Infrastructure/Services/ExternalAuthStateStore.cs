using Core.Application.Abstractions;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cache-backed <see cref="IExternalAuthStateStore"/>: 10-minute TTL, single use. The state handle is 32 random
/// bytes (base64url); only its SHA-256 digest is used as cache key.
/// </summary>
public sealed class ExternalAuthStateStore : IExternalAuthStateStore
{
    private const string KeyPrefix = "auth:ext-state:";
    private const string ConsumedPrefix = "auth:ext-state-used:";
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private readonly ICacheService _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalAuthStateStore"/>.
    /// </summary>
    public ExternalAuthStateStore(ICacheService cache)
    {
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<string> CreateAsync(
        ExternalAuthStateTicket ticket,
        CancellationToken ct = default
    )
    {
        ticket.CreatedAtUtc = DateTime.UtcNow;
        var state = OpaqueTokenHelper.NewToken();
        await _cache.SetAsync(KeyPrefix + OpaqueTokenHelper.Hash(state), ticket, Ttl, ct);
        return state;
    }

    /// <inheritdoc />
    public async Task<ExternalAuthStateTicket?> ConsumeAsync(
        string state,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(state) || state.Length > 256)
            return null;

        var hash = OpaqueTokenHelper.Hash(state);
        var key = KeyPrefix + hash;
        var ticket = await _cache.GetAsync<ExternalAuthStateTicket>(key, ct);
        if (ticket is null)
            return null;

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
