using System.Security.Claims;
using global::Identity.Application.Queries.GetOidcProfileClaims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="OidcServerController"/> covering token exchange, userinfo claims, logout, and consent tickets.
/// </summary>
public sealed partial class OidcServerController
{
    // ═══════════════════════════════════════════════════════════
    //  /connect/token — Token Endpoint
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Token endpoint — exchanges authorization codes for access + ID tokens.
    /// </summary>
    [HttpPost("~/connect/token")]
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
            return SignIn(
                result.Principal,
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        }

        // For client_credentials grant
        if (request.IsClientCredentialsGrantType())
        {
            var clientId = request.ClientId;
            if (!string.IsNullOrEmpty(clientId))
            {
                var application = await _applicationManager.FindByClientIdAsync(clientId);
                if (application != null)
                {
                    var displayName = await _applicationManager.GetDisplayNameAsync(application);
                    var claims = new List<Claim>
                    {
                        new(OpenIddictConstants.Claims.Subject, clientId),
                        new(OpenIddictConstants.Claims.Name, displayName ?? "Service Account"),
                    };

                    var identity = new ClaimsIdentity(
                        claims,
                        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                    );

                    var ccPrincipal = new ClaimsPrincipal(identity);
                    ccPrincipal.SetScopes(request.GetScopes());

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

    private bool ValidateConsentTicket(
        string submittedTicket,
        string userId,
        string? clientId,
        string? scope
    )
    {
        if (string.IsNullOrEmpty(submittedTicket))
            return false;

        try
        {
            var decrypted = _protector.Unprotect(submittedTicket);
            var parts = decrypted.Split('|');
            if (parts.Length != 4)
                return false;

            var ticketUserId = parts[0];
            var ticketClientId = parts[1];
            var ticketScope = parts[2];
            var ticketTimestamp = long.Parse(parts[3]);

            if (ticketUserId != userId || ticketClientId != clientId || ticketScope != scope)
                return false;

            // Ticket expires after 15 minutes to prevent replay attacks window
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ticketTimestamp <= 900;
        }
        catch
        {
            return false;
        }
    }

    private async Task<ClaimsPrincipal> BuildOidcPrincipalAsync(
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
        var isAdmin = sourcePrincipal.FindFirst("admin")?.Value;
        var tenantId = sourcePrincipal.FindFirst("tenantId")?.Value;

        if (userId != null)
            claims.Add(new Claim(OpenIddictConstants.Claims.Subject, userId));
        if (username != null)
        {
            claims.Add(new Claim(OpenIddictConstants.Claims.Name, username));
            claims.Add(new Claim(OpenIddictConstants.Claims.PreferredUsername, username));
        }

        if (isAdmin != null)
            claims.Add(new Claim("admin", isAdmin));
        if (tenantId != null)
            claims.Add(new Claim("tenant_id", tenantId));

        var requestedScopes = request.GetScopes();

        if (userId != null && Guid.TryParse(userId, out var userGuid))
        {
            var profileResult = await _mediator.Send(
                new GetOidcProfileClaimsQuery(userGuid, isAdmin == "true", requestedScopes)
            );

            if (profileResult.IsSuccess && profileResult.Value != null)
            {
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
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.GivenName, profile.FirstName)
                        );
                    if (!string.IsNullOrEmpty(profile.LastName))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.FamilyName, profile.LastName)
                        );
                    if (!string.IsNullOrEmpty(profile.Picture))
                        claims.Add(new Claim(OpenIddictConstants.Claims.Picture, profile.Picture));
                    if (!string.IsNullOrEmpty(profile.PhoneNumber))
                        claims.Add(
                            new Claim(OpenIddictConstants.Claims.PhoneNumber, profile.PhoneNumber)
                        );
                }

                if (requestedScopes.Contains(OpenIddictConstants.Scopes.Roles))
                {
                    var role = isAdmin == "true" ? "admin" : "user";
                    claims.Add(new Claim(OpenIddictConstants.Claims.Role, role));
                }
            }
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
                    "admin" or "tenant_id" =>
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

    private static string BuildOidcQueryString(OpenIddictRequest request)
    {
        var parts = new List<string>();

        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
        }

        Add("client_id", request.ClientId);
        Add("redirect_uri", request.RedirectUri);
        Add("response_type", request.ResponseType);
        Add("scope", request.Scope);
        Add("state", request.State);
        Add("code_challenge", request.CodeChallenge);
        Add("code_challenge_method", request.CodeChallengeMethod);
        Add("nonce", request.Nonce);
        Add("response_mode", request.ResponseMode);
        Add("prompt", request.Prompt);
        Add("login_hint", request.LoginHint);

        return string.Join("&", parts);
    }
}
