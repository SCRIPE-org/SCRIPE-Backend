using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Customer identity and authentication state.
/// </summary>
public class CustomerAccount : AggregateRoot<Guid>, IConcurrencyAwareEntity
{
    /// <summary>The customer account's first name.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? FirstName { get; set; }

    /// <summary>The customer account's last name.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? LastName { get; set; }

    /// <summary>The customer account's middle name.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? MiddleName { get; set; }

    /// <summary>The customer's date of birth.</summary>
    [AuditRedacted]
    public DateTime? BirthDate { get; set; }

    /// <summary>The customer account's email address.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? Email { get; set; }

    /// <summary>The customer's government national identifier.</summary>
    [AuditRedacted]
    [MaxLength(50)]
    public string? NationalId { get; set; }

    /// <summary>Optional numeric gender code.</summary>
    public int? Gender { get; set; }

    /// <summary>Profile avatar storage path or URL.</summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? ImagePath { get; set; }

    /// <summary>Country name or ISO code.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? Country { get; set; }

    /// <summary>Governorate, state, or province.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? Government { get; set; }

    /// <summary>City of residence.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? City { get; set; }

    /// <summary>Contact phone number.</summary>
    [AuditRedacted]
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    /// <summary>Unique login username.</summary>
    [AuditRedacted]
    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    /// <summary>Hashed password credential.</summary>
    [AuditRedacted]
    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    /// <summary>Bitmask of external identity providers linked to this customer account.</summary>
    public int Providers { get; set; }

    /// <summary>Whether the customer account's email address has been verified.</summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>Whether the customer account's phone number has been verified.</summary>
    public bool IsPhoneVerified { get; set; }

    /// <summary>UTC timestamp of the last successful login.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Consecutive failed login attempts count.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>UTC timestamp when account lockout expires, if locked.</summary>
    public DateTime? LockoutEnd { get; set; }

    /// <summary>Identifier of the tenant that owns this customer account.</summary>
    public Guid TenantId { get; set; }

    // 2FA Fields
    /// <summary>Base32-encoded or encrypted (<c>$tfa1$</c>) TOTP secret key.</summary>
    [AuditRedacted]
    [MaxLength(512)]
    public string? TwoFactorSecret { get; set; }

    /// <summary>Whether two-factor authentication is enabled for this customer account.</summary>
    public bool IsTwoFactorEnabled { get; set; }

    /// <summary>Serialized JSON store of hashed two-factor backup codes.</summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    /// <summary>Hash of the most recently consumed TOTP code for replay protection.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }

    /// <summary>UTC timestamp when the last TOTP code was consumed.</summary>
    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    /// <summary>
    /// Set to true when a DSR Restriction request is active for this customer account.
    /// Managed by IdentityUserDataRestrictor via DSR workflow.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    /// <summary>
    /// Whether the customer has completed account activation and established credentials.
    /// Existing active customer accounts remain activated (default true).
    /// </summary>
    public bool IsAccountActivated { get; set; } = true;

    /// <summary>
    /// When true, the customer must change their password upon next login.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>UTC timestamp of the last password change for expiry policy checks.</summary>
    public DateTime? PasswordLastChanged { get; set; }

    /// <summary>SHA-256 hash of the one-time bulk account activation token.</summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? AccountSetupTokenHash { get; set; }

    /// <summary>Expiry UTC timestamp for the account setup token.</summary>
    public DateTime? AccountSetupTokenExpiry { get; set; }

    /// <summary>Number of failed validation attempts against the current setup token.</summary>
    public int AccountSetupTokenFailedAttempts { get; set; }

    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant Tenant { get; set; } = default!;

    // ─── Rich Domain Behaviors (DDD Compliance) ───────────────────

    /// <summary>Stores a two-factor secret and hashed backup codes pending confirmation.</summary>
    public void EnableTwoFactor(string secret, IReadOnlyList<string> hashedBackupCodes)
    {
        if (IsTwoFactorEnabled)
        {
            throw new InvalidOperationException("Two-factor authentication is already enabled.");
        }

        TwoFactorSecret = secret;
        var backupCodes = ValueObjects.BackupCodes.Create([.. hashedBackupCodes]);
        BackupCodesJson = backupCodes.Serialize();
        // Two-factor authentication is prepared but only marked as enabled on successful verification confirmation
    }

    /// <summary>Confirms two-factor authentication activation after TOTP verification.</summary>
    public void ConfirmTwoFactor()
    {
        IsTwoFactorEnabled = true;
    }

    /// <summary>Disables two-factor authentication and clears stored secrets and replay tracking.</summary>
    public void DisableTwoFactor()
    {
        IsTwoFactorEnabled = false;
        TwoFactorSecret = null;
        BackupCodesJson = null;
        LastTwoFactorCodeUsed = null;
        LastTwoFactorCodeUsedAt = null;
    }

    /// <summary>Verifies a TOTP code against the stored secret using the provided verifier delegate.</summary>
    public bool VerifyTotpCode(string code, Func<string, string, bool> verifyCode)
    {
        if (!IsTwoFactorEnabled || string.IsNullOrEmpty(TwoFactorSecret))
        {
            return false;
        }

        return verifyCode(TwoFactorSecret, code);
    }

    /// <summary>Verifies and consumes a single-use backup code if matched.</summary>
    public bool VerifyAndConsumeBackupCode(string rawCode, Func<string, string> hashBackupCode)
    {
        if (!IsTwoFactorEnabled || string.IsNullOrEmpty(BackupCodesJson))
        {
            return false;
        }

        var backupCodes = ValueObjects.BackupCodes.Deserialize(BackupCodesJson);
        if (backupCodes.VerifyAndConsume(rawCode, hashBackupCode))
        {
            BackupCodesJson = backupCodes.Serialize();
            return true;
        }

        return false;
    }

    /// <summary>Checks whether a TOTP code was replayed within the replay window and records usage.</summary>
    public bool CheckAndTrackTotpReplay(string code, Func<string, string> hashCode)
    {
        var hashedCode = hashCode(code);
        if (LastTwoFactorCodeUsedAt.HasValue)
        {
            var timeSinceLastUse = DateTime.UtcNow - LastTwoFactorCodeUsedAt.Value;
            if (timeSinceLastUse.TotalSeconds < 180 && LastTwoFactorCodeUsed == hashedCode)
            {
                return false; // Code was replayed within 60 seconds
            }
        }

        LastTwoFactorCodeUsed = hashedCode;
        LastTwoFactorCodeUsedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>Verifies a plaintext password against the stored password hash.</summary>
    public bool VerifyPassword(string password, Func<string, string, bool> verifyPassword)
    {
        return verifyPassword(password, PasswordHash);
    }

    /// <summary>Increments failed login attempts and sets account lockout when the threshold is reached.</summary>
    public void RecordFailedAttempt(int maxFailedAttempts, int lockoutMinutes)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= maxFailedAttempts)
        {
            LockoutEnd = DateTime.UtcNow.AddMinutes(lockoutMinutes);
        }
    }

    /// <summary>Resets failed login attempt counter and clears lockout expiry.</summary>
    public void ResetFailedAttempts()
    {
        FailedLoginAttempts = 0;
        LockoutEnd = null;
    }

    /// <summary>
    /// Records that this customer account is being deleted, so modules holding a cross-module reference pointer at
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
            new Core.Domain.Events.EntityDeletedEvent(
                "identity.customer-account",
                Id,
                TenantId,
                wasSoftDeleted
            )
        );

    /// <summary>Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.</summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>Advances the optimistic concurrency token on mutation.</summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
