using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/security.
/// Handles 15-minute Biometric Sudo elevation, CIDR allowlist updates, and Emergency Account Lockdown.
/// </summary>
/// <param name="Payload">Security action and posture update payload.</param>
public sealed record UpdateAccountSecurityCommand(UpdateAccountSecurityRequest Payload)
    : ICommand<AccountSecurityDto>,
        IIdempotentCommand,
        IInvalidatesCache
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the security profile.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when account security state changes.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["AccountSecurity:", "AccountContext:", "AccountSessions:"];
}
