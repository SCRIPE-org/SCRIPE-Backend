using System.Security.Claims;
using Core.Application.Authorization;
using global::Identity.Application.Queries.GetOidcProfileClaims;
using global::Identity.Application.Queries.ValidateOidcClientCredentials;
using global::Identity.Application.Queries.ValidateOidcTokenPrincipal;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="OidcServerController"/> covering token exchange and OIDC principal claims.
/// </summary>
public sealed partial class OidcServerController
{
    // ═══════════════════════════════════════════════════════════
    //  /connect/token — Token Endpoint
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Token endpoint — exchanges authorization codes, refresh tokens, and client credentials
    /// after re-validating live principal, tenant, and OAuth application status.
    /// </summary>
    [HttpPost("~/connect/token")]
    [AllowAnonymous]
    public async Task<IActionResult> Exchange()
    {
        var request =
            HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved."
            );

        // For authorization_code / refresh_token flows
        var result = await HttpContext.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

        if (result.Succeeded && result.Principal != null)
        {
            var subjectValue =
                result.Principal.GetClaim(OpenIddictConstants.Claims.Subject)
                ?? result.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!Guid.TryParse(subjectValue, out var subjectId))
            {
                return ForbidOidcError(
                    OpenIddictConstants.Errors.InvalidGrant,
                    "The token is no longer valid."
                );
            }

            if (!AccountPrincipalTypes.TryReadSessionPrincipal(result.Principal, out var isOperationalUser))
            {
                return ForbidOidcError(
                    OpenIddictConstants.Errors.InvalidGrant,
                    "The token is no longer valid."
                );
            }

            var principalCheck = await _mediator.Send(
                new ValidateOidcTokenPrincipalQuery(subjectId, isOperationalUser, request.ClientId),
                HttpContext.RequestAborted
            );

            if (!principalCheck.IsSuccess)
            {
                return ForbidOidcError(
                    OpenIddictConstants.Errors.InvalidGrant,
                    "The token is no longer valid."
                );
            }

            return SignIn(
                result.Principal,
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        }

        // For client_credentials grant
        if (request.IsClientCredentialsGrantType())
        {
            var clientId = request.ClientId;
            if (!string.IsNullOrWhiteSpace(clientId))
            {
                var clientCheck = await _mediator.Send(
                    new ValidateOidcClientCredentialsQuery(clientId),
                    HttpContext.RequestAborted
                );

                if (!clientCheck.IsSuccess || clientCheck.Value is null)
                {
                    return ForbidOidcError(
                        OpenIddictConstants.Errors.InvalidClient,
                        "The client application is inactive or unavailable."
                    );
                }

                var application = await _applicationManager.FindByClientIdAsync(clientId);
                if (application != null)
                {
                    var displayName = await _applicationManager.GetDisplayNameAsync(application);
                    var claims = new List<Claim>
                    {
                        new(OpenIddictConstants.Claims.Subject, clientId),
                        new(OpenIddictConstants.Claims.Name, displayName ?? "Service Account"),
                    };

                    if (clientCheck.Value.TenantId is { } clientTenantId)
                    {
                        claims.Add(new Claim("tenantId", clientTenantId.ToString()));
                    }

                    var identity = new ClaimsIdentity(
                        claims,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );

                    var ccPrincipal = new ClaimsPrincipal(identity);
                    ccPrincipal.SetScopes(request.GetScopes());

                    if (clientCheck.Value.AccessTokenLifetimeMinutes > 0)
                    {
                        ccPrincipal.SetAccessTokenLifetime(
                            TimeSpan.FromMinutes(clientCheck.Value.AccessTokenLifetimeMinutes)
                        );
                    }

                    foreach (var claim in ccPrincipal.Claims)
                    {
                        claim.SetDestinations(
                            OpenIddictConstants.Destinations.AccessToken,
                            OpenIddictConstants.Destinations.IdentityToken
                        );
                    }

                    return SignIn(
                        ccPrincipal,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );
                }
            }
        }

        return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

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

        if (grantedScopes.Contains(OpenIddictConstants.Scopes.Email) && !string.IsNullOrEmpty(profile.Email))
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

    private ForbidResult ForbidOidcError(string error, string description) =>
        Forbid(
            properties: new AuthenticationProperties(
                new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
                }
            ),
            authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

    private async Task<ClaimsPrincipal?> BuildOidcPrincipalAsync(
        ClaimsPrincipal sourcePrincipal,
        OpenIddictRequest request
    )
    {
        var claims = new List<Claim>();

        var userId =
            sourcePrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? sourcePrincipal.FindFirst("sub")?.Value;
        var username =
            sourcePrincipal.FindFirst(ClaimTypes.Name)?.Value
            ?? sourcePrincipal.FindFirst("username")?.Value;
        if (!AccountPrincipalTypes.TryReadSessionPrincipal(sourcePrincipal, out var isOperationalUser))
        {
            return null;
        }

        var principalFamily = isOperationalUser
            ? AccountPrincipalTypes.User
            : AccountPrincipalTypes.CustomerAccount;
        var tenantId = sourcePrincipal.FindFirst("tenantId")?.Value;

        if (userId != null)
            claims.Add(new Claim(OpenIddictConstants.Claims.Subject, userId));
        if (username != null)
        {
            claims.Add(new Claim(OpenIddictConstants.Claims.Name, username));
            claims.Add(new Claim(OpenIddictConstants.Claims.PreferredUsername, username));
        }

        claims.Add(new Claim(AccountPrincipalTypes.ClaimName, principalFamily));
        claims.Add(new Claim("operational_user", isOperationalUser ? "true" : "false"));
        if (tenantId != null)
            claims.Add(new Claim("tenantId", tenantId));

        var requestedScopes = request.GetScopes();

        if (userId == null || !Guid.TryParse(userId, out var userGuid))
        {
            return null;
        }

        var profileResult = await _mediator.Send(
            new GetOidcProfileClaimsQuery(userGuid, isOperationalUser, requestedScopes),
            HttpContext.RequestAborted
        );

        if (!profileResult.IsSuccess || profileResult.Value is null)
        {
            return null;
        }

        var profile = profileResult.Value;

        if (
            requestedScopes.Contains(OpenIddictConstants.Scopes.Email)
            && !string.IsNullOrEmpty(profile.Email)
        )
        {
            claims.Add(new Claim(OpenIddictConstants.Claims.Email, profile.Email));
            claims.Add(
                new Claim(
                    OpenIddictConstants.Claims.EmailVerified,
                    profile.IsEmailVerified.ToString().ToLower()
                )
            );
        }

        if (requestedScopes.Contains(OpenIddictConstants.Scopes.Profile))
        {
            if (!string.IsNullOrEmpty(profile.FirstName))
                claims.Add(new Claim(OpenIddictConstants.Claims.GivenName, profile.FirstName));
            if (!string.IsNullOrEmpty(profile.LastName))
                claims.Add(new Claim(OpenIddictConstants.Claims.FamilyName, profile.LastName));
            if (!string.IsNullOrEmpty(profile.Picture))
                claims.Add(new Claim(OpenIddictConstants.Claims.Picture, profile.Picture));
            if (!string.IsNullOrEmpty(profile.PhoneNumber))
                claims.Add(new Claim(OpenIddictConstants.Claims.PhoneNumber, profile.PhoneNumber));
        }

        if (requestedScopes.Contains(OpenIddictConstants.Scopes.Roles))
        {
            claims.Add(new Claim(OpenIddictConstants.Claims.Role, principalFamily));
        }

        foreach (var claim in claims)
        {
            claim.SetDestinations(
                claim.Type switch
                {
                    OpenIddictConstants.Claims.Subject
                    or OpenIddictConstants.Claims.Name
                    or OpenIddictConstants.Claims.PreferredUsername
                    or OpenIddictConstants.Claims.Email
                    or OpenIddictConstants.Claims.EmailVerified
                    or OpenIddictConstants.Claims.GivenName
                    or OpenIddictConstants.Claims.FamilyName
                    or OpenIddictConstants.Claims.Picture
                    or OpenIddictConstants.Claims.PhoneNumber
                    or OpenIddictConstants.Claims.Role =>
                    [
                        OpenIddictConstants.Destinations.AccessToken,
                        OpenIddictConstants.Destinations.IdentityToken,
                    ],
                    AccountPrincipalTypes.ClaimName or "operational_user" or "tenantId" =>
                    [
                        OpenIddictConstants.Destinations.AccessToken,
                        OpenIddictConstants.Destinations.IdentityToken,
                    ],
                    _ => [OpenIddictConstants.Destinations.AccessToken],
                }
            );
        }

        var identity = new ClaimsIdentity(
            claims,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

        var oidcPrincipal = new ClaimsPrincipal(identity);
        oidcPrincipal.SetScopes(request.GetScopes());

        return oidcPrincipal;
    }
}
