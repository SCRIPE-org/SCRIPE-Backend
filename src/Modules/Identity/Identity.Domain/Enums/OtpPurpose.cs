namespace Identity.Domain.Enums;

/// <summary>
/// Purposes for which one-time passcodes (OTPs) are issued and verified.
/// </summary>
public enum OtpPurpose
{
    /// <summary>
    /// Verifies ownership of an email address.
    /// </summary>
    EmailVerification = 1,

    /// <summary>
    /// Verifies ownership of a phone number.
    /// </summary>
    PhoneVerification = 2,

    /// <summary>
    /// Authorizes a password reset flow.
    /// </summary>
    PasswordReset = 3,

    /// <summary>
    /// Second-factor challenge during authentication.
    /// </summary>
    TwoFactorAuth = 4,

    /// <summary>
    /// Completes initial account activation and setup.
    /// </summary>
    AccountSetup = 5,

    /// <summary>
    /// Verifies email ownership during self-service tenant signup.
    /// </summary>
    SignupEmailVerification = 6,

    /// <summary>
    /// Passwordless login via phone one-time passcode.
    /// </summary>
    PhoneOtpLogin = 7,
}
