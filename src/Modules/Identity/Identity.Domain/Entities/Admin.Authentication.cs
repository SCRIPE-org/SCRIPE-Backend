namespace Identity.Domain.Entities;

/// <summary>
/// Domain methods for <see cref="Admin"/> authentication, two-factor management, and lockout policies.
/// </summary>
// ARCH-EXEMPT: Partial class of Admin which inherits AuditableEntity in Admin.cs
/// <summary>
/// Represents the Admin type.
/// </summary>
public partial class Admin
{
    /// <summary>
    /// Initiates two-factor authentication configuration by storing the secret and hashed backup codes.
    /// </summary>
    /// <param name="secret">The base32 TOTP secret key.</param>
    /// <param name="hashedBackupCodes">The list of pre-hashed backup codes.</param>
    /// <exception cref="InvalidOperationException">Thrown if two-factor authentication is already enabled.</exception>
    public void EnableTwoFactor(string secret, List<string> hashedBackupCodes)
    {
        if (IsTwoFactorEnabled)
        {
            throw new InvalidOperationException("Two-factor authentication is already enabled.");
        }

        TwoFactorSecret = secret;
        var backupCodes = ValueObjects.BackupCodes.Create(hashedBackupCodes);
        BackupCodesJson = backupCodes.Serialize();
    }

    /// <summary>
    /// Confirms that two-factor authentication setup was successfully verified.
    /// </summary>
    public void ConfirmTwoFactor()
    {
        IsTwoFactorEnabled = true;
    }

    /// <summary>
    /// Disables two-factor authentication and clears secrets and backup codes.
    /// </summary>
    public void DisableTwoFactor()
    {
        IsTwoFactorEnabled = false;
        TwoFactorSecret = null;
        BackupCodesJson = null;
        LastTwoFactorCodeUsed = null;
        LastTwoFactorCodeUsedAt = null;
    }

    /// <summary>
    /// Verifies a submitted TOTP code using the provided verification function.
    /// </summary>
    /// <param name="code">The user-provided 6-digit TOTP code.</param>
    /// <param name="verifyCode">A delegate that verifies the code against the stored secret.</param>
    /// <returns>True if 2FA is active and the code matches; otherwise false.</returns>
    public bool VerifyTotpCode(string code, Func<string, string, bool> verifyCode)
    {
        if (!IsTwoFactorEnabled || string.IsNullOrEmpty(TwoFactorSecret))
        {
            return false;
        }

        return verifyCode(TwoFactorSecret, code);
    }

    /// <summary>
    /// Verifies and consumes a backup code, persisting the updated backup codes list if successful.
    /// </summary>
    /// <param name="rawCode">The raw backup code entered by the user.</param>
    /// <param name="hashBackupCode">A delegate that produces the cryptographic hash of the raw code.</param>
    /// <returns>True if a valid backup code was matched and consumed; otherwise false.</returns>
    public bool VerifyAndConsumeBackupCode(string rawCode, Func<string, string> hashBackupCode)
    {
        if (!IsTwoFactorEnabled || string.IsNullOrEmpty(BackupCodesJson))
        {
            return false;
        }

        var backupCodes = ValueObjects.BackupCodes.Deserialize(BackupCodesJson);
        var inputHash = hashBackupCode(rawCode);

        if (backupCodes.Consume(inputHash))
        {
            BackupCodesJson = backupCodes.Serialize();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Checks whether a TOTP code was already used recently to prevent replay attacks.
    /// </summary>
    /// <param name="code">The submitted TOTP code.</param>
    /// <param name="hashCode">A delegate to hash the code.</param>
    /// <returns>True if the code was not replayed within the 60-second window; otherwise false.</returns>
    public bool CheckAndTrackTotpReplay(string code, Func<string, string> hashCode)
    {
        var hashedCode = hashCode(code);
        if (LastTwoFactorCodeUsedAt.HasValue)
        {
            var timeSinceLastUse = DateTime.UtcNow - LastTwoFactorCodeUsedAt.Value;
            if (timeSinceLastUse.TotalSeconds < 60 && LastTwoFactorCodeUsed == hashedCode)
            {
                return false; // Code was replayed within 60 seconds
            }
        }

        LastTwoFactorCodeUsed = hashedCode;
        LastTwoFactorCodeUsedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>
    /// Verifies a plain-text password against the stored password hash.
    /// </summary>
    /// <param name="password">The candidate plain-text password.</param>
    /// <param name="verifyPassword">A delegate that verifies the password against the stored hash.</param>
    /// <returns>True if the password matches; otherwise false.</returns>
    public bool VerifyPassword(string password, Func<string, string, bool> verifyPassword)
    {
        return verifyPassword(password, PasswordHash);
    }

    /// <summary>
    /// Records an invalid login attempt and applies account lockout if threshold is exceeded.
    /// </summary>
    /// <param name="maxFailedAttempts">The maximum allowed failed login attempts before lockout.</param>
    /// <param name="lockoutMinutes">The lockout duration in minutes.</param>
    public void RecordFailedAttempt(int maxFailedAttempts, int lockoutMinutes)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= maxFailedAttempts)
        {
            LockoutEnd = DateTime.UtcNow.AddMinutes(lockoutMinutes);
        }
    }

    /// <summary>
    /// Resets the failed login counter and clears the lockout status upon successful authentication.
    /// </summary>
    public void ResetFailedAttempts()
    {
        FailedLoginAttempts = 0;
        LockoutEnd = null;
    }

    /// <summary>
    /// Updates the admin's serialized dashboard and UI preferences.
    /// </summary>
    /// <param name="adminSettingsJson">The JSON string representing updated user preferences.</param>
    public void UpdateAdminSettings(string? adminSettingsJson)
    {
        AdminSettingsJson = adminSettingsJson;
    }

    /// <summary>
    /// Records that this admin is being deleted and publishes an <see cref="Core.Domain.Events.EntityDeletedEvent"/>
    /// so external modules holding reference pointers (e.g., custom fields) can safely clean them up.
    /// </summary>
    /// <param name="wasSoftDeleted">Indicates whether the deletion is a soft delete.</param>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent(
                "identity.admin",
                Id,
                TenantId,
                wasSoftDeleted
            )
        );
}
