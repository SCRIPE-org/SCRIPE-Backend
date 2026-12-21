using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to revoke a refresh token.
/// </summary>
[NaturallyIdempotent("Natural idempotency: HTTP DELETE/revocation of refresh token")]
public sealed record RevokeRefreshTokenCommand(string RefreshToken)
    : ICommand,
        IInvalidatesCache,
        IPreAuthRlsRequest
{
    /// <summary>Gets the cache key prefixes invalidated when a refresh token is revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "CustomerAccount:"];
}
