using System.Security.Claims;
using Core.Application.Authorization;
using global::Identity.Application.Queries.GetOidcIdentity;

namespace API.Controllers;

/// <summary>
/// Refresh-cookie binding validation helpers for <see cref="OidcServerController"/>.
/// </summary>
public sealed partial class OidcServerController
{
    private async Task<bool> IsOidcSessionActiveAsync(
        ClaimsPrincipal sessionPrincipal,
        CancellationToken ct
    )
    {
        if (
            !Request.Cookies.TryGetValue(_refreshCookieName, out var refreshTokenValue)
            || string.IsNullOrEmpty(refreshTokenValue)
        )
        {
            return false;
        }

        var userIdRaw =
            sessionPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? sessionPrincipal.FindFirst("sub")?.Value;
        if (!Guid.TryParse(userIdRaw, out var sessionUserId))
        {
            return false;
        }

        if (
            !AccountPrincipalTypes.TryReadSessionPrincipal(sessionPrincipal, out var sessionIsOperationalUser)
        )
        {
            return false;
        }

        var identityCheck = await _mediator.Send(new GetOidcIdentityQuery(refreshTokenValue), ct);
        return identityCheck.IsSuccess
            && identityCheck.Value is not null
            && identityCheck.Value.Id == sessionUserId
            && identityCheck.Value.IsOperationalUser == sessionIsOperationalUser;
    }
}
