using System.Security.Claims;
using Core.Application.Common;
using global::Identity.Application.Abstractions;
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

    private IActionResult FailureRedirect(string origin, bool isLink, string code)
    {
        var path = isLink ? FrontendCallbackPath : FrontendLoginPath;
        return Redirect($"{origin}{path}?error={Uri.EscapeDataString(code)}");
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
