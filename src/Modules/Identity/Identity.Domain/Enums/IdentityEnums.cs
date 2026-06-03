namespace Identity.Domain.Enums;

/// <summary>
/// Gender options
/// </summary>
public enum Gender
{
    Male = 1,
    Female = 2,
    Other = 3,
    PreferNotToSay = 4,
}

/// <summary>
/// Authentication providers (flags for multiple providers)
/// </summary>
[Flags]
public enum AuthProvider
{
    None = 0,
    Local = 1,
    Google = 2,
    Facebook = 4,
    Apple = 8,
    Microsoft = 16,
    Oidc = 32,
    Saml = 64,
}

/// <summary>
/// OTP purposes
/// </summary>
public enum OtpPurpose
{
    EmailVerification = 1,
    PhoneVerification = 2,
    PasswordReset = 3,
    TwoFactorAuth = 4,
    AccountSetup = 5,
    SignupEmailVerification = 6,
    PhoneOtpLogin = 7,
}

/// <summary>
/// Pricing model for login themes in the marketplace.
/// </summary>
public enum ThemePricingType
{
    /// <summary>Available to ALL tenants regardless of edition.</summary>
    Free = 0,

    /// <summary>
    /// Included with editions at or above MinTierLevel.
    /// Can ALSO be individually purchasable (if IsAlsoBuyable = true + Price set).
    /// </summary>
    EditionGated = 1,

    /// <summary>
    /// ONLY available via one-time purchase. Never included in any edition.
    /// </summary>
    StandaloneOnly = 2,
}
