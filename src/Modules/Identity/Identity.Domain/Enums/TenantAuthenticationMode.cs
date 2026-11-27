namespace Identity.Domain.Enums;

/// <summary>
/// Explicit authentication mode governing whether local password authentication
/// and password-based recovery remain permitted alongside federated SSO.
/// Defaults to <see cref="Hybrid"/> to preserve existing tenants unless explicitly restricted.
/// </summary>
public enum TenantAuthenticationMode
{
    /// <summary>
    /// Both configured local password credentials and federated SSO providers are allowed.
    /// </summary>
    Hybrid = 0,

    /// <summary>
    /// Federated SSO is mandatory; standard local password login, Forgot Password,
    /// password reset, local password setup, and password change are blocked except
    /// through an explicitly authorized, audited break-glass path.
    /// </summary>
    SsoOnly = 1,
}
