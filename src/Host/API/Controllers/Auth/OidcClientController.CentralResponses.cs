using Core.Application.Common;
using global::Identity.Application.Commands.Auth;

namespace API.Controllers;

/// <summary>
/// Safe error mapping and session body serialization helpers for <see cref="OidcClientController"/>.
/// </summary>
public sealed partial class OidcClientController
{
    private static string BuildErrorRedirectUrl(string origin, string errorCode, string? state)
    {
        var baseRedirect =
            $"{origin.TrimEnd('/')}{CentralCallbackPath}?error_code={Uri.EscapeDataString(errorCode)}";
        if (string.IsNullOrWhiteSpace(state) || state.Length > 256)
            return baseRedirect;

        return $"{baseRedirect}&state={Uri.EscapeDataString(state.Trim())}";
    }

    private static string MapSafeIdpError(string rawError)
    {
        var normalized = rawError.Trim().ToLowerInvariant();
        return AllowedIdpErrorCodes.Contains(normalized) ? normalized : "idp_error";
    }

    private static string MapSafeFailureCode(Error error) =>
        error.Code switch
        {
            ErrorCodes.AccountLocked => "account_locked",
            ErrorCodes.AccountDeactivated => "account_deactivated",
            ErrorCodes.InvalidCredentials => "invalid_credentials",
            ErrorCodes.InvalidId => "invalid_provider",
            "SSO_SUBJECT_MISMATCH" => "sso_subject_mismatch",
            "SSO_IDENTITY_LINKED_ELSEWHERE" => "sso_identity_linked_elsewhere",
            "NO_LINKED_ACCOUNT" => "no_linked_account",
            "CROSS_TENANT_ORIGIN_FORBIDDEN" => "cross_tenant_origin_forbidden",
            "INVALID_RETURN_ORIGIN" => "invalid_return_origin",
            "SSO_CSRF_FAILED" => "sso_csrf_failed",
            "SSO_LOGIN_CSRF_MISMATCH" => "sso_csrf_failed",
            _ => "oidc_callback_failed",
        };

    /// <summary>
    /// Shapes the session/second-factor/link outcome. <c>refreshToken</c> and <c>staySignedIn</c> are consumed and
    /// stripped by <c>CookieAuthMiddleware</c> (httpOnly cookie); a pending second factor carries
    /// <c>twoFactorPendingToken</c> and no tokens; a link carries <c>linked = true</c> and no tokens.
    /// </summary>
    private static object ToSessionBody(OidcAuthResult authResult)
    {
        if (authResult.Linked)
        {
            return new
            {
                linked = true,
                providerName = authResult.ProviderName,
                email = authResult.Email,
            };
        }

        if (authResult.HandoffCode is not null)
        {
            return new
            {
                type = authResult.Type,
                accessToken = authResult.AccessToken,
                refreshToken = authResult.RefreshToken,
                expiresAt = authResult.ExpiresAt,
                providerName = authResult.ProviderName,
                email = authResult.Email,
                subscriptionStatus = authResult.SubscriptionStatus,
                gracePhase = authResult.GracePhase,
                editionName = authResult.EditionName,
                requires2FA = authResult.Requires2FA,
                twoFactorPendingToken = authResult.TwoFactorPendingToken,
                staySignedIn = authResult.StaySignedIn,
                mustChangePassword = authResult.MustChangePassword,
                requireMfaEnrollment = authResult.RequireMfaEnrollment,
                handoffCode = authResult.HandoffCode,
                handoffState = authResult.HandoffState,
                returnOrigin = authResult.ReturnOrigin,
                returnPath = authResult.ReturnPath,
            };
        }

        return new
        {
            type = authResult.Type,
            accessToken = authResult.AccessToken,
            refreshToken = authResult.RefreshToken,
            expiresAt = authResult.ExpiresAt,
            providerName = authResult.ProviderName,
            email = authResult.Email,
            subscriptionStatus = authResult.SubscriptionStatus,
            gracePhase = authResult.GracePhase,
            editionName = authResult.EditionName,
            requires2FA = authResult.Requires2FA,
            twoFactorPendingToken = authResult.TwoFactorPendingToken,
            staySignedIn = authResult.StaySignedIn,
            mustChangePassword = authResult.MustChangePassword,
            requireMfaEnrollment = authResult.RequireMfaEnrollment,
        };
    }
}
