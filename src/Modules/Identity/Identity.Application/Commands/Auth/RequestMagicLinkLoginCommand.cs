using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Requests a passwordless magic-link login email.
/// Response is always generic (enumeration-safe) — never reveals account existence.
/// </summary>
public sealed record RequestMagicLinkLoginCommand(string Email, string? TenantId = null)
    : ICommand<MagicLinkRequestResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a magic-link token is issued.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
