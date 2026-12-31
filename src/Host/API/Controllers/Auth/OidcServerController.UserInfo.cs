using System.Security.Claims;
using Core.Application.Authorization;
using global::Identity.Application.Queries.GetOidcProfileClaims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;

namespace API.Controllers;

public sealed partial class OidcServerController
{
    // ═══════════════════════════════════════════════════════════
    //  /connect/userinfo — OIDC Core §5.3 Protected Resource
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Returns strictly the OpenID Connect claims permitted by the validated delegated access
    /// token's granted scopes. Protected exclusively by <see cref="OidcGrantConstants.ValidationScheme"/>
    /// so authorization withdrawal immediately rejects previously issued access tokens with HTTP 401.
    /// </summary>
    [Authorize(AuthenticationSchemes = OidcGrantConstants.ValidationScheme)]
    [HttpGet("~/connect/userinfo")]
    [HttpPost("~/connect/userinfo")]
    [ProducesResponseType(typeof(IDictionary<string, object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UserInfo()
    {
        var subjectRaw =
            User.GetClaim(OpenIddictConstants.Claims.Subject)
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (
            !Guid.TryParse(subjectRaw, out var subjectId)
            || subjectId == Guid.Empty
            || !AccountPrincipalTypes.TryReadSessionPrincipal(User, out var isOperationalUser)
        )
        {
            return Challenge(
                properties: new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictValidationAspNetCoreConstants.Properties.Error] =
                            OpenIddictConstants.Errors.InvalidToken,
                        [OpenIddictValidationAspNetCoreConstants.Properties.ErrorDescription] =
                            "The access token does not represent a valid delegated user principal.",
                    }
                ),
                authenticationSchemes: OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
            );
        }

        var grantedScopes = User.GetScopes();
        var profileResult = await _mediator.Send(
            new GetOidcProfileClaimsQuery(subjectId, isOperationalUser, grantedScopes),
            HttpContext.RequestAborted
        );
        if (!profileResult.IsSuccess || profileResult.Value is null)
        {
            return Challenge(
                properties: new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictValidationAspNetCoreConstants.Properties.Error] =
                            OpenIddictConstants.Errors.InvalidToken,
                        [OpenIddictValidationAspNetCoreConstants.Properties.ErrorDescription] =
                            "The user account associated with this access token is no longer active.",
                    }
                ),
                authenticationSchemes: OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
            );
        }

        var profile = profileResult.Value;
        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [OpenIddictConstants.Claims.Subject] = subjectId.ToString("D"),
        };

        if (
            grantedScopes.Contains(OpenIddictConstants.Scopes.Email)
            && !string.IsNullOrEmpty(profile.Email)
        )
        {
            claims[OpenIddictConstants.Claims.Email] = profile.Email;
            claims[OpenIddictConstants.Claims.EmailVerified] = profile.IsEmailVerified;
        }

        if (grantedScopes.Contains(OpenIddictConstants.Scopes.Profile))
        {
            var username =
                User.GetClaim(OpenIddictConstants.Claims.Name)
                ?? User.FindFirst(ClaimTypes.Name)?.Value;
            if (!string.IsNullOrEmpty(username))
            {
                claims[OpenIddictConstants.Claims.Name] = username;
                claims[OpenIddictConstants.Claims.PreferredUsername] = username;
            }
            if (!string.IsNullOrEmpty(profile.FirstName))
                claims[OpenIddictConstants.Claims.GivenName] = profile.FirstName;
            if (!string.IsNullOrEmpty(profile.LastName))
                claims[OpenIddictConstants.Claims.FamilyName] = profile.LastName;
            if (!string.IsNullOrEmpty(profile.Picture))
                claims[OpenIddictConstants.Claims.Picture] = profile.Picture;
            if (!string.IsNullOrEmpty(profile.PhoneNumber))
                claims[OpenIddictConstants.Claims.PhoneNumber] = profile.PhoneNumber;
        }

        if (grantedScopes.Contains(OpenIddictConstants.Scopes.Roles))
        {
            claims[OpenIddictConstants.Claims.Role] = isOperationalUser
                ? AccountPrincipalTypes.User
                : AccountPrincipalTypes.CustomerAccount;
        }

        return Ok(claims);
    }
}
