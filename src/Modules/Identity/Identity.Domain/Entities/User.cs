using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// User entity - PURE DATA CLASS.
/// </summary>
public class User : AggregateRoot<Guid>
{
    [MaxLength(100)]
    public string? FirstName { get; set; }

    [MaxLength(100)]
    public string? LastName { get; set; }

    [MaxLength(100)]
    public string? MiddleName { get; set; }

    public DateTime? BirthDate { get; set; }

    [MaxLength(100)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? NationalId { get; set; }

    public int? Gender { get; set; }

    [MaxLength(500)]
    public string? ImagePath { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(100)]
    public string? Government { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    public int Providers { get; set; }

    public bool IsEmailVerified { get; set; }
    public bool IsPhoneVerified { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEnd { get; set; }

    public Guid TenantId { get; set; }

    // 2FA Fields
    [MaxLength(100)]
    public string? TwoFactorSecret { get; set; }
    public bool IsTwoFactorEnabled { get; set; }

    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }
    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    /// <summary>
    /// Set to true when a DSR Restriction request is active for this user.
    /// Managed by IdentityUserDataRestrictor via DSR workflow.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    public virtual Tenant Tenant { get; set; } = default!;

    // ─── Rich Domain Behaviors (DDD Compliance) ───────────────────

    public void EnableTwoFactor(string secret, List<string> hashedBackupCodes)
    {
        if (IsTwoFactorEnabled)
        {
            throw new InvalidOperationException("Two-factor authentication is already enabled.");
        }

        TwoFactorSecret = secret;
        var backupCodes = ValueObjects.BackupCodes.Create(hashedBackupCodes);
        BackupCodesJson = backupCodes.Serialize();
        // Two-factor authentication is prepared but only marked as enabled on successful verification confirmation
    }

    public void ConfirmTwoFactor()
    {
        IsTwoFactorEnabled = true;
    }

    public void DisableTwoFactor()
    {
        IsTwoFactorEnabled = false;
        TwoFactorSecret = null;
        BackupCodesJson = null;
        LastTwoFactorCodeUsed = null;
        LastTwoFactorCodeUsedAt = null;
    }

    public bool VerifyTotpCode(string code, Func<string, string, bool> verifyCode)
    {
        if (!IsTwoFactorEnabled || string.IsNullOrEmpty(TwoFactorSecret))
        {
            return false;
        }

        return verifyCode(TwoFactorSecret, code);
    }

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

    public bool VerifyPassword(string password, Func<string, string, bool> verifyPassword)
    {
        return verifyPassword(password, PasswordHash);
    }

    public void RecordFailedAttempt(int maxFailedAttempts, int lockoutMinutes)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= maxFailedAttempts)
        {
            LockoutEnd = DateTime.UtcNow.AddMinutes(lockoutMinutes);
        }
    }

    public void ResetFailedAttempts()
    {
        FailedLoginAttempts = 0;
        LockoutEnd = null;
    }
}

