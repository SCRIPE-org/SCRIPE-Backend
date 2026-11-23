namespace Identity.Application.Commands.Auth;

/// <summary>
/// Outcome of verifying a TOTP code with replay and monotonic time-step enforcement.
/// </summary>
public enum TotpVerificationStatus
{
    /// <summary>The code matched within the allowed window and was not replayed.</summary>
    Valid = 0,

    /// <summary>The code did not match the secret or 2FA is not properly configured.</summary>
    InvalidCode = 1,

    /// <summary>The code or its TOTP time-step was already consumed within the active replay window.</summary>
    Replayed = 2,
}
