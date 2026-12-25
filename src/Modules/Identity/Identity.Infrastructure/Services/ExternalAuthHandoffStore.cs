using Core.Application.Abstractions;
using Core.Application.Authorization;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Distributed-cache-backed single-use store for <see cref="ExternalAuthHandoffTicket"/>.
/// Indexes tickets under <c>auth:ext-handoff:{sha256(code)}</c> for at most 120 seconds,
/// enforces constant-time <c>State</c> verification, burns the ticket if state mismatches,
/// and claims single-use atomically via <see cref="ICacheService.TryAddAsync{T}"/> before
/// returning any ticket payload (<c>GAP-04</c>).
/// </summary>
public sealed class ExternalAuthHandoffStore : IExternalAuthHandoffStore
{
    private const string KeyPrefix = "auth:ext-handoff:";
    private const string UsedPrefix = "auth:ext-handoff-used:";
    private static readonly TimeSpan TicketTtl = TimeSpan.FromSeconds(120);

    private readonly ICacheService _cache;
    private readonly IDateTimeProvider _clock;

    /// <summary>Initializes a new instance of <see cref="ExternalAuthHandoffStore"/>.</summary>
    public ExternalAuthHandoffStore(ICacheService cache, IDateTimeProvider clock)
    {
        _cache = cache;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<IssuedHandoffHandle> CreateAsync(
        ExternalAuthHandoffTicket ticket,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(ticket);
        if (!AccountPrincipalTypes.IsValidFamily(ticket.PrincipalType))
        {
            throw new ArgumentException(
                "Handoff ticket PrincipalType must be 'user' or 'customer_account'.",
                nameof(ticket)
            );
        }
        var state = string.IsNullOrWhiteSpace(ticket.State)
            ? ExternalAuthTokenHash.NewToken()
            : ticket.State;
        var rawCode = ExternalAuthTokenHash.NewToken();
        var hash = ExternalAuthTokenHash.Hash(rawCode);
        var now = _clock.UtcNow;

        var storedTicket = new ExternalAuthHandoffTicket
        {
            State = state,
            Protocol = ticket.Protocol,
            Purpose = ticket.Purpose,
            ReturnOrigin = ticket.ReturnOrigin,
            ReturnPath = ReturnPathSanitizer.Sanitize(
                ticket.ReturnPath,
                string.Equals(
                    ticket.Purpose,
                    ExternalAuthPurposes.Link,
                    StringComparison.OrdinalIgnoreCase
                )
                    ? "/account/security"
                    : "/"
            ),
            TargetTenantId = ticket.TargetTenantId,
            TargetTenantCode = ticket.TargetTenantCode,
            StaySignedIn = ticket.StaySignedIn,
            PrincipalType = ticket.PrincipalType,
            PrincipalId = ticket.PrincipalId,
            ExpectedLinkAdminId = ticket.ExpectedLinkAdminId,
            Linked = ticket.Linked,
            PendingExternalLink = ticket.PendingExternalLink,
            ProviderName = ticket.ProviderName,
            Email = ticket.Email,
            ProviderKey = ticket.ProviderKey,
            IdentityProviderId = ticket.IdentityProviderId,
            RequiresWorkspaceSelection = ticket.RequiresWorkspaceSelection,
            WorkspaceSelectionToken = ticket.WorkspaceSelectionToken,
            AvailableWorkspaces = ticket.AvailableWorkspaces,
            Requires2FA = ticket.Requires2FA,
            TwoFactorPendingToken = ticket.TwoFactorPendingToken,
            AccessToken = ticket.AccessToken,
            RefreshToken = ticket.RefreshToken,
            ExpiresAt = ticket.ExpiresAt,
            SubscriptionStatus = ticket.SubscriptionStatus,
            GracePhase = ticket.GracePhase,
            EditionName = ticket.EditionName,
            MustChangePassword = ticket.MustChangePassword,
            RequireMfaEnrollment = ticket.RequireMfaEnrollment,
            BrowserBindingHash = ticket.BrowserBindingHash,
            CreatedAtUtc = now,
        };

        var deadline = GetDeadline(storedTicket);
        if (deadline > now)
            await _cache.SetAsync(KeyPrefix + hash, storedTicket, deadline - now, ct);
        return new IssuedHandoffHandle(rawCode, state, deadline);
    }

    /// <inheritdoc />
    public async Task<ExternalAuthHandoffConsumeResult> ConsumeAsync(
        string code,
        string state,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            return new ExternalAuthHandoffConsumeResult(
                ExternalAuthHandoffConsumeStatus.NotFoundOrExpired
            );

        var hash = ExternalAuthTokenHash.Hash(code.Trim());
        var cacheKey = KeyPrefix + hash;
        var usedKey = UsedPrefix + hash;

        var ticket = await _cache.GetAsync<ExternalAuthHandoffTicket>(cacheKey, ct);
        if (ticket is null || GetDeadline(ticket) <= _clock.UtcNow)
            return new ExternalAuthHandoffConsumeResult(
                ExternalAuthHandoffConsumeStatus.NotFoundOrExpired
            );

        if (!ExternalAuthTokenHash.FixedTimeEquals(ticket.State, state.Trim()))
        {
            await _cache.TryAddAsync(usedKey, new ConsumedMarker(), TicketTtl, ct);
            await _cache.RemoveAsync(cacheKey, ct);
            return new ExternalAuthHandoffConsumeResult(
                ExternalAuthHandoffConsumeStatus.StateMismatch
            );
        }

        var claimed = await _cache.TryAddAsync(usedKey, new ConsumedMarker(), TicketTtl, ct);
        await _cache.RemoveAsync(cacheKey, ct);
        if (!claimed)
            return new ExternalAuthHandoffConsumeResult(
                ExternalAuthHandoffConsumeStatus.AlreadyRedeemed
            );

        return new ExternalAuthHandoffConsumeResult(
            ExternalAuthHandoffConsumeStatus.Succeeded,
            ticket
        );
    }

    private static DateTime GetDeadline(ExternalAuthHandoffTicket ticket)
    {
        var deadline = ticket.CreatedAtUtc.Add(TicketTtl);
        if (
            ticket.Purpose == ExternalAuthPurposes.Login
            && !ticket.Requires2FA
            && !ticket.RequiresWorkspaceSelection
            && ticket.ExpiresAt is { } expiry
        )
        {
            // The issuer's UTC expiry includes fractional seconds. JWT exp is whole seconds.
            var jwtExpiry = expiry.AddTicks(-(expiry.Ticks % TimeSpan.TicksPerSecond));
            if (jwtExpiry < deadline)
                return jwtExpiry;
        }
        return deadline;
    }

    private sealed class ConsumedMarker
    {
        public bool Used { get; set; } = true;
    }
}
