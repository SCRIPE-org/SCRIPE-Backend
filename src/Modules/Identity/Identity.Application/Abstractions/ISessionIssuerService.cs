using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Authoritative, policy-driven session and JWT token issuer uniting all administrator and
/// end-user authentication channels (password, 2FA, passkey, OIDC, SAML, passwordless, refresh,
/// self-service signup, impersonation, and password change session rotation).
/// Enforces consistent stage ordering (<c>MFA Challenge -&gt; MustChangePassword -&gt; RequireMfaEnrollment</c>),
/// <see cref="ISecurityPolicyService.GetEffectivePolicyAsync"/> session/TTL/concurrency ceilings,
/// and deterministic <see cref="RefreshToken.AbsoluteExpiresAt"/> bounds.
/// </summary>
public interface ISessionIssuerService
{
    /// <summary>
    /// Evaluates MFA challenge, password expiry, mandatory 2FA enrollment, and session limits
    /// for an administrator and issues an access/refresh pair (or 2FA pending challenge).
    /// </summary>
    Task<Result<SessionIssueResult>> IssueAdminSessionAsync(
        AdminSessionIssueRequest request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Evaluates MFA challenge, password expiry, mandatory 2FA enrollment, and session limits
    /// for an end-user and issues an access/refresh pair (or 2FA pending challenge).
    /// </summary>
    Task<Result<SessionIssueResult>> IssueCustomerAccountSessionAsync(
        CustomerAccountSessionIssueRequest request,
        CancellationToken ct = default
    );
}
