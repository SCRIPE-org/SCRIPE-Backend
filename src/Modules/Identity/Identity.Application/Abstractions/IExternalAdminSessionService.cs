using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Single implementation of "an external identity has been resolved to this admin — now issue the session":
/// suspension / deactivation / <c>LockoutEnd</c> checks, the shared <see cref="HybridMfaPolicy"/>, JWT + refresh
/// token issuance and the set-based <c>LastLoginAt</c> stamp. Used by OIDC, the OIDC workspace picker and SAML so
/// the security rules cannot drift between protocols.
/// </summary>
public interface IExternalAdminSessionService
{
    /// <summary>
    /// Completes an external admin login.
    /// </summary>
    /// <param name="adminId">The admin the external identity resolved to.</param>
    /// <param name="source">Primary-factor label for the pending-2FA ticket: <c>oidc</c>, <c>oauth2</c>, <c>saml</c>.</param>
    /// <param name="trustIdpMfa"><c>IdentityProvider.TrustIdpMfa</c> of the provider that authenticated the user.</param>
    /// <param name="mfaSatisfied">Whether the assertion/ID token itself proves MFA (<c>amr</c>/<c>acr</c>/<c>AuthnContextClassRef</c>).</param>
    /// <param name="staySignedIn">Whether the session should persist (7-day vs 24-hour refresh token).</param>
    /// <param name="ipAddress">Client IP recorded on the refresh token.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<Result<ExternalAdminLoginOutcome>> CompleteLoginAsync(
        Guid adminId,
        string source,
        bool trustIdpMfa,
        bool mfaSatisfied,
        bool staySignedIn,
        string? ipAddress,
        CancellationToken ct = default
    );
}
