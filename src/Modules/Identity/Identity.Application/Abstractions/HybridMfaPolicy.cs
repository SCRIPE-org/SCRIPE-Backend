using Identity.Domain.Entities;

namespace Identity.Application.Abstractions;

/// <summary>
/// Single source of truth for the "Hybrid IdP MFA Trust" decision shared by every non-password primary factor
/// (OIDC / OAuth2, SAML, magic link, phone OTP).
/// </summary>
/// <remarks>
/// A SCRIPE second factor (TOTP / backup code via <c>TwoFactorPendingToken</c>) is required when the admin has
/// enrolled two-factor authentication, UNLESS the identity provider is trusted to have performed MFA
/// (<c>IdentityProvider.TrustIdpMfa</c>) or the assertion itself proves MFA (<c>amr</c> / <c>acr</c> /
/// <c>AuthnContextClassRef</c> =&gt; <c>mfaSatisfied</c>).
/// Parity with password login: a tenant that merely <em>requires</em> 2FA but whose admin has not enrolled yet
/// cannot be challenged (there is nothing to verify), so enrolment enforcement stays with the existing
/// enrolment gate exactly like <c>AdminLoginCommandHandler</c>; no second behaviour is invented here.
/// </remarks>
public static class HybridMfaPolicy
{
    /// <summary>
    /// Returns <c>true</c> when the login must be parked behind a <c>TwoFactorPendingToken</c>.
    /// </summary>
    /// <param name="admin">The authenticated admin.</param>
    /// <param name="trustIdpMfa">Provider-level "treat this IdP's login as MFA" flag (false for magic link / OTP).</param>
    /// <param name="mfaSatisfied">Whether the assertion/ID token proves MFA (false for magic link / OTP).</param>
    public static bool RequiresSecondFactor(global::Identity.Domain.Entities.User admin, bool trustIdpMfa, bool mfaSatisfied) =>
        admin.IsTwoFactorEnabled && !(trustIdpMfa || mfaSatisfied);
}
