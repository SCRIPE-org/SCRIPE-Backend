using System.Security.Claims;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Origin validation, failure-code mapping and SAML claim extraction helpers for <see cref="SamlClientController"/>.
/// </summary>
public sealed partial class SamlClientController
{
    private const string Saml2NameIdClaimType =
        "http://schemas.itfoxtec.com/ws/2014/02/identity/claims/saml2nameid";

    private static readonly string[] EmailClaimTypes =
    [
        ClaimTypes.Email,
        "email",
        "mail",
        "emailaddress",
        "urn:oid:0.9.2342.19200300.100.1.3",
        "urn:oid:1.2.840.113549.1.9.1",
    ];

    /// <summary>
    /// Resolves the frontend origin the browser is sent back to: the ticket's <c>ReturnOrigin</c> re-validated against the
    /// platform allow-list, else the provider's tenant/platform frontend fallback origin (also validated), otherwise the
    /// platform frontend. Never a value taken from the callback request.
    /// </summary>
    private async Task<string> ResolveFrontendOriginAsync(
        ExternalAuthStateTicket? ticket,
        string? fallbackOrigin,
        CancellationToken ct
    )
    {
        var candidate = ticket?.ReturnOrigin;
        if (
            !string.IsNullOrWhiteSpace(candidate)
            && Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && await _redirectUriValidator.IsAllowedAsync(candidate, ct)
        )
        {
            return uri.GetLeftPart(UriPartial.Authority);
        }

        if (
            !string.IsNullOrWhiteSpace(fallbackOrigin)
            && Uri.TryCreate(fallbackOrigin, UriKind.Absolute, out var fallbackUri)
            && await _redirectUriValidator.IsAllowedAsync(fallbackOrigin, ct)
        )
        {
            return fallbackUri.GetLeftPart(UriPartial.Authority);
        }

        return _urlResolver.GetPlatformUrl(string.Empty).TrimEnd('/');
    }

    private async Task<string> ResolveSafeInitiationOriginAsync(
        string? returnOrigin,
        string? redirectUri,
        CancellationToken ct
    )
    {
        var fallback = _tenancySettings?.Value.GetEffectiveAuthBaseUrl();
        var validated = await ResolveFrontendOriginAsync(
            string.IsNullOrWhiteSpace(returnOrigin)
                ? null
                : new ExternalAuthStateTicket { ReturnOrigin = returnOrigin },
            redirectUri,
            ct
        );

        if (
            string.IsNullOrWhiteSpace(returnOrigin)
            && string.IsNullOrWhiteSpace(redirectUri)
            && !string.IsNullOrWhiteSpace(fallback)
        )
        {
            return fallback;
        }

        return validated;
    }

    private async Task<IActionResult> IssueLegacyLoginCodeRedirectAsync(
        string origin,
        SamlAuthResult result,
        CancellationToken ct
    )
    {
        var code = Guid.NewGuid().ToString("N");
        var exchangeState = Guid.NewGuid().ToString("N");
        await _cache.SetAsync(
            $"saml-login-code:{code}",
            new SamlPendingLoginData
            {
                State = exchangeState,
                AccessToken = result.AccessToken,
                RefreshToken = result.RefreshToken,
                Type = result.Type,
                SubscriptionStatus = result.SubscriptionStatus,
                GracePhase = result.GracePhase,
                EditionName = result.EditionName,
                Requires2FA = result.Requires2FA,
                TwoFactorPendingToken = result.TwoFactorPendingToken,
                ExpiresAt = result.ExpiresAt,
                MustChangePassword = result.MustChangePassword,
                StaySignedIn = result.StaySignedIn,
                RequireMfaEnrollment = result.RequireMfaEnrollment,
            },
            SamlLoginCodeLifetime,
            ct
        );

        return Redirect($"{origin}{FrontendCallbackPath}?code={code}&state={exchangeState}");
    }

    private IActionResult FailureRedirect(string origin, bool isLink, string code)
    {
        if (_federationOptions?.Value.IsUnifiedHandoffActive ?? false)
        {
            return Redirect(
                $"{origin.TrimEnd('/')}{CentralCallbackPath}?error_code={Uri.EscapeDataString(code)}"
            );
        }

        var path = isLink ? FrontendCallbackPath : FrontendLoginPath;
        return Redirect($"{origin}{path}?error={Uri.EscapeDataString(code)}");
    }

    private async Task<IActionResult> RedirectViaUnifiedHandoffAsync(
        string origin,
        string returnPath,
        bool isLink,
        ExternalAuthStateTicket ticket,
        SamlAuthResult result,
        CancellationToken ct
    )
    {
        var needsContinuation =
            !isLink && (result.RequiresWorkspaceSelection || result.Requires2FA);

        var pendingExternalLink =
            isLink
            && result.DeferExternalLinkCommit
            && result.ExpectedLinkAdminId.HasValue
            && result.RawIdentityProviderId.HasValue
                ? new ExternalAuthPendingLinkData(
                    result.ExpectedLinkAdminId.Value,
                    result.RawIdentityProviderId.Value,
                    result.ProviderName ?? string.Empty,
                    result.ProviderKey ?? string.Empty,
                    result.Email,
                    result.DisplayName
                )
                : null;

        if (!AccountPrincipalTypes.IsValidFamily(result.Type))
            return FailureRedirect(origin, isLink, "invalid_principal_type");

        var handoff = await _handoffStore!.CreateAsync(
            new ExternalAuthHandoffTicket
            {
                State = ExternalAuthTokenHash.NewToken(),
                Protocol = "saml",
                Purpose = isLink ? ExternalAuthPurposes.Link : ExternalAuthPurposes.Login,
                ReturnOrigin = origin,
                ReturnPath = returnPath,
                TargetTenantId = result.TargetTenantId ?? ticket.TargetTenantId,
                TargetTenantCode = result.TargetTenantCode ?? ticket.TargetTenantCode,
                StaySignedIn = isLink ? false : result.StaySignedIn || ticket.StaySignedIn,
                PrincipalType = result.Type,
                ExpectedLinkAdminId = isLink ? ticket.LinkAdminId : null,
                Linked = isLink,
                PendingExternalLink = pendingExternalLink,
                ProviderName = result.ProviderName,
                Email = result.Email,
                ProviderKey = result.ProviderKey,
                IdentityProviderId = result.IdentityProviderId,
                RequiresWorkspaceSelection = !isLink && result.RequiresWorkspaceSelection,
                WorkspaceSelectionToken = !isLink ? result.WorkspaceSelectionToken : null,
                AvailableWorkspaces = !isLink ? result.AvailableWorkspaces : null,
                Requires2FA = !isLink && result.Requires2FA,
                TwoFactorPendingToken = !isLink ? result.TwoFactorPendingToken : null,
                AccessToken = isLink ? null : result.AccessToken,
                RefreshToken = isLink ? null : result.RefreshToken,
                ExpiresAt = isLink ? null : result.ExpiresAt,
                SubscriptionStatus = isLink ? null : result.SubscriptionStatus,
                GracePhase = isLink ? null : result.GracePhase,
                EditionName = isLink ? null : result.EditionName,
                MustChangePassword = !isLink && result.MustChangePassword,
                RequireMfaEnrollment = !isLink && result.RequireMfaEnrollment,
                BrowserBindingHash = isLink
                    ? null
                    : result.BrowserBindingHash ?? ticket.BrowserBindingHash,
            },
            ct
        );

        var authBase =
            _tenancySettings?.Value.GetEffectiveAuthBaseUrl()
            ?? _urlResolver.GetPlatformUrl(string.Empty).TrimEnd('/');
        var targetBase = needsContinuation ? authBase : origin.TrimEnd('/');
        var targetPath = needsContinuation ? CentralContinuePath : CentralCallbackPath;
        return Redirect(
            $"{targetBase}{targetPath}?code={Uri.EscapeDataString(handoff.Code)}&state={Uri.EscapeDataString(handoff.State)}"
        );
    }

    private static string MapFailureCode(Error error) =>
        error.Code switch
        {
            "NO_LINKED_ACCOUNT" => "no_linked_account_saml",
            ErrorCodes.AccountLocked => "account_locked",
            ErrorCodes.AccountDeactivated => "account_deactivated",
            "SSO_SUBJECT_MISMATCH" => "sso_subject_mismatch",
            "SSO_IDENTITY_LINKED_ELSEWHERE" => "sso_identity_linked_elsewhere",
            _ => GenericFailureCode,
        };

    private static string? ExtractSubject(ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? principal.FindFirst(Saml2NameIdClaimType)?.Value;

    /// <summary>First asserted value that looks like an e-mail address (attribute, then the NameID itself).</summary>
    private static string? ExtractEmail(ClaimsPrincipal principal, string subject)
    {
        foreach (var type in EmailClaimTypes)
        {
            foreach (var claim in principal.FindAll(type))
            {
                if (LooksLikeEmail(claim.Value))
                    return claim.Value.Trim();
            }
        }

        return LooksLikeEmail(subject) ? subject.Trim() : null;
    }

    private static string? ExtractDisplayName(ClaimsPrincipal principal)
    {
        var name =
            principal.FindFirst(ClaimTypes.Name)?.Value
            ?? principal.FindFirst("displayName")?.Value
            ?? principal.FindFirst("name")?.Value;
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        var given = principal.FindFirst(ClaimTypes.GivenName)?.Value;
        var surname = principal.FindFirst(ClaimTypes.Surname)?.Value;
        var combined = $"{given} {surname}".Trim();
        return combined.Length > 0 ? combined : null;
    }

    private static bool LooksLikeEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var at = value.IndexOf('@');
        return at > 0 && at < value.Length - 1 && value.IndexOf('@', at + 1) < 0;
    }
}
