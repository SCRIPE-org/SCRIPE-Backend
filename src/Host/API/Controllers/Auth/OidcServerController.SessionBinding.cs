using System.Security.Claims;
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

        var sessionIsAdmin = string.Equals(
            sessionPrincipal.FindFirst("admin")?.Value,
            "true",
            StringComparison.OrdinalIgnoreCase
        );

        var identityCheck = await _mediator.Send(new GetOidcIdentityQuery(refreshTokenValue), ct);
        return identityCheck.IsSuccess
            && identityCheck.Value is not null
            && identityCheck.Value.Id == sessionUserId
            && identityCheck.Value.IsAdmin == sessionIsAdmin;
    }
}
