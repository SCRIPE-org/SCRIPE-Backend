using API.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace API.Controllers;

public sealed partial class OidcServerController
{
    private async Task<IActionResult> RedirectToLoginForAuthorizeAsync(
        AuthenticateResult? authResult
    )
    {
        if (authResult is { Succeeded: true })
        {
            await HttpContext.SignOutAsync("OidcSession");
        }

        var returnUrl =
            Request.PathBase
            + Request.Path
            + QueryString.Create(
                Request.HasFormContentType
                    ? Request.Form.Select(x =>
                        KeyValuePair.Create<string, string?>(x.Key, x.Value.ToString())
                    )
                    : Request.Query.Select(x =>
                        KeyValuePair.Create<string, string?>(x.Key, x.Value.ToString())
                    )
            );

        return Redirect($"/oidc/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
    }

    private async Task<IActionResult> RedirectToConsentAsync(
        OpenIddictRequest request,
        global::Identity.Domain.Entities.OAuthApplication oauthApp,
        string userId,
        string? clientId,
        CancellationToken ct
    )
    {
        // CSRF PROTECTION: Generate a secure consent_ticket
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var ticketData = $"{userId}|{clientId}|{request.Scope}|{timestamp}";
        var consentTicket = _protector.Protect(ticketData);

        var decoupleInteractive =
            _federationOptions?.Value is
            { Enabled: true, DecoupleIdpInteractiveFrontendUrl: true };
        var frontendUrl =
            !decoupleInteractive
            && oauthApp.TenantId.HasValue
            && _tenantUrlResolver is not null
                ? (
                    await _tenantUrlResolver.GetFrontendBaseUrlAsync(oauthApp.TenantId.Value, ct)
                ).TrimEnd('/')
                : OidcInteractiveUrlResolver.ResolveInteractiveFrontendBaseUrl(
                    _configuration,
                    _tenantUrlResolver,
                    _federationOptions,
                    _tenancyOptions
                );
        var oidcQueryString = BuildOidcQueryString(request);
        var displayName = oauthApp.DisplayName ?? clientId;

        var consentUrl =
            $"{frontendUrl}/authorize?{oidcQueryString}&display_name={Uri.EscapeDataString(displayName ?? "")}&consent_ticket={Uri.EscapeDataString(consentTicket)}";

        return Redirect(consentUrl);
    }

    private IActionResult? ValidateAuthorizePostConsent(
        OpenIddictRequest request,
        string userId,
        string? clientId,
        bool mustValidateConsentTicket
    )
    {
        if (!Request.HasFormContentType)
        {
            return Forbid("OidcSession");
        }

        if (
            mustValidateConsentTicket
            && !ValidateConsentTicket(
                Request.Form["consent_ticket"].ToString(),
                userId,
                clientId,
                request.Scope
            )
        )
        {
            return Forbid("OidcSession");
        }

        // Explicit Deny: let OpenIddict redirect ONLY to the pre-registered redirect_uri
        // with error=access_denied (blocks client-side open redirect and javascript: XSS).
        if (IsConsentDenied(Request.Form))
        {
            return Forbid(
                properties: new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] =
                            OpenIddictConstants.Errors.AccessDenied,
                        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                            "The user denied access to this application.",
                    }
                ),
                authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        }

        return null;
    }
}
