namespace Identity.Domain.Enums;

/// <summary>
/// Authentication providers supported by the identity system (bit-flag combinable).
/// </summary>
[Flags]
public enum AuthProvider
{
    /// <summary>
    /// No authentication provider configured.
    /// </summary>
    None = 0,

    /// <summary>
    /// Local username or email and password authentication.
    /// </summary>
    Local = 1,

    /// <summary>
    /// Google OAuth or OpenID Connect authentication.
    /// </summary>
    Google = 2,

    /// <summary>
    /// Facebook OAuth authentication.
    /// </summary>
    Facebook = 4,

    /// <summary>
    /// Sign in with Apple external authentication.
    /// </summary>
    Apple = 8,

    /// <summary>
    /// Microsoft Entra ID external authentication.
    /// </summary>
    Microsoft = 16,

    /// <summary>
    /// Generic OpenID Connect external authentication provider.
    /// </summary>
    Oidc = 32,

    /// <summary>
    /// SAML 2.0 enterprise single sign-on provider.
    /// </summary>
    Saml = 64,
}
