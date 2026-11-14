using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// User entity - PURE DATA CLASS.
/// </summary>
public class User : AggregateRoot<Guid>
{
    [AuditRedacted]
    [MaxLength(100)]
    public string? FirstName { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? LastName { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? MiddleName { get; set; }

    [AuditRedacted]
    public DateTime? BirthDate { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? Email { get; set; }

    [AuditRedacted]
    [MaxLength(50)]
    public string? NationalId { get; set; }

    public int? Gender { get; set; }

    [AuditRedacted]
    [MaxLength(500)]
    public string? ImagePath { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? Country { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? Government { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? City { get; set; }

    [AuditRedacted]
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [AuditRedacted]
    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    [AuditRedacted]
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
    [AuditRedacted]
    [MaxLength(100)]
    public string? TwoFactorSecret { get; set; }
    public bool IsTwoFactorEnabled { get; set; }

    [AuditRedacted]
    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    [AuditRedacted]
    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }
    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    /// <summary>
    /// Set to true when a DSR Restriction request is active for this user.
    /// Managed by IdentityUserDataRestrictor via DSR workflow.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    /// <summary>
    /// Whether the user has completed initial account activation and established credentials.
    /// Existing active users remain activated (default true).
    /// </summary>
    public bool IsAccountActivated { get; set; } = true;

    /// <summary>
    /// When true, the user must change their password upon next login.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>SHA-256 hash of the one-time bulk account activation token.</summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? AccountSetupTokenHash { get; set; }

    /// <summary>Expiry UTC timestamp for the account setup token.</summary>
    public DateTime? AccountSetupTokenExpiry { get; set; }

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

    /// <summary>
    /// Records that this user is being deleted, so modules holding a cross-module reference pointer at
    /// it — such as CustomFields, for <c>UserReference</c>/<c>EntityReference</c> values — can clear
    /// that pointer. Call this IMMEDIATELY BEFORE the repository delete, in the same unit of work:
    /// <c>BaseDbContext.CaptureOutboxMessages</c> sweeps domain events into the outbox before
    /// <c>base.SaveChangesAsync</c>, so the event and the delete commit together or not at all.
    ///
    /// <para>
    /// A method on the entity rather than the handler constructing the event itself, because
    /// <c>AddDomainEvent</c> is protected — and that turns out to be the better shape anyway: the
    /// entity-type key below is a fact about THIS type, so a caller cannot pass the wrong one.
    /// </para>
    ///
    /// <para>
    /// The key literal must stay identical to the one registered in
    /// <c>Core.Application.CoreEntityTypeCatalog</c>; Identity.Domain cannot reference the catalog to
    /// share a constant with it (Core.Application sits above the domain). A test asserts the two agree
    /// rather than leaving it to review — see <c>EntityDeletedEventPublisherTests</c>.
    /// </para>
    /// </summary>
    /// <param name="wasSoftDeleted">
    /// False only for a genuine physical delete. Defaults to true because
    /// <c>BaseDbContext</c> converts a tracked delete into a soft delete, which is what the ordinary
    /// delete command actually performs.
    /// </param>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent("identity.user", Id, TenantId, wasSoftDeleted)
        );
}
