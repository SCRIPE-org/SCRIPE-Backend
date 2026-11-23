namespace Identity.Application.Abstractions;

/// <summary>
/// Two-Factor Authentication service interface.
/// Handles TOTP generation, verification, and backup codes.
/// </summary>
public interface ITfaService
{
    /// <summary>
    /// Generates a new 2FA secret and returns setup data including QR code.
    /// </summary>
    TfaSetupResult GenerateSetupInfo(string email, string issuer = "SCRIPE");

    /// <summary>
    /// Verifies a TOTP code against the secret.
    /// </summary>
    bool VerifyCode(string secret, string code);

    /// <summary>
    /// Verifies a TOTP code against the secret and outputs the matched 30-second UNIX time-step
    /// for monotonic cross-request replay protection.
    /// </summary>
    bool VerifyCodeWithStep(string secret, string code, out long matchedStep);

    /// <summary>
    /// Generates backup codes for account recovery.
    /// </summary>
    List<string> GenerateBackupCodes(int count = 10);

    /// <summary>
    /// Hashes a backup code for secure storage.
    /// </summary>
    string HashBackupCode(string code);

    /// <summary>
    /// Verifies a backup code against stored hashes.
    /// </summary>
    bool VerifyBackupCode(string code, IEnumerable<string> hashedCodes);

    /// <summary>
    /// Hashes a 2FA code to prevent replay attacks.
    /// </summary>
    string HashCode(string code);
}
