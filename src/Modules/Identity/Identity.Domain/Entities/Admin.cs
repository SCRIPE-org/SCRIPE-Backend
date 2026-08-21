using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Admin entity - PURE DATA CLASS.
/// All behavior handled by services/command handlers.
/// </summary>
public class Admin : AggregateRoot<Guid>
{
    [MaxLength(100)]
    public string? FirstName { get; set; }

    [MaxLength(100)]
    public string? LastName { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Email address for receiving system emails, payment links, and account setup.
    /// Required and unique per tenant.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Email { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    /// <summary>
    /// The tenant this admin belongs to.
    /// Null means admin has no specific tenant (could be system admin if IsSuperAdmin is true)
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Indicates if this admin is a super/system admin with access to all tenants.
    /// Only valid when TenantId is null.
    /// </summary>
    public bool IsSuperAdmin { get; set; }

    /// <summary>
    /// Whether this admin is protected from deletion, demotion, or transfer.
    /// Protected admins are critical for tenant operation.
    /// </summary>
    public bool IsProtected { get; set; }

    /// <summary>
    /// Cached flag indicating this is the last super admin in their tenant.
    /// Used for fast validation without DB queries.
    /// Recalculated on admin create/delete/transfer/role changes.
    /// </summary>
    public bool IsLastSuperAdminInTenant { get; set; }

    /// <summary>
    /// H1: Tracks WHY an admin was deactivated. Used by Resume to only reactivate
    /// subscription-deactivated admins (not manually-deactivated ones).
    /// Null = never deactivated or unknown legacy reason.
    /// </summary>
    [MaxLength(50)]
    public string? DeactivationReason { get; set; }

    /// <summary>
    /// Whether the admin has completed the account setup flow (set their password).
    /// False = locked account, cannot log in until setup is complete.
    /// </summary>
    public bool IsAccountActivated { get; set; }

    /// <summary>
    /// When true, the admin must change their password on next login.
    /// Set when an admin is created with a manual password and the creator
    /// enables "force password change". Cleared after the admin changes their password.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>
    /// SHA256 hash of the one-time account setup token.
    /// Null = no pending setup or token already consumed.
    /// </summary>
    [MaxLength(200)]
    public string? AccountSetupTokenHash { get; set; }

    /// <summary>
    /// Expiry timestamp for the account setup token (24h from generation).
    /// </summary>
    public DateTime? AccountSetupTokenExpiry { get; set; }

    /// <summary>
    /// SHA256 hash of the one-time passwordless magic-link login token.
    /// Null = no pending magic-link or already consumed.
    /// 10-minute TTL; single-use; stored as hash only.
    /// </summary>
    [MaxLength(64)]
    public string? MagicLinkTokenHash { get; set; }

    /// <summary>
    /// Expiry UTC for the magic-link token (10 min from generation).
    /// </summary>
    public DateTime? MagicLinkTokenExpiry { get; set; }

    /// <summary>
    /// SHA256 hash of the one-time password-reset magic-link token (AdminRequestPasswordResetCommandHandler's
    /// "magic-link" delivery method). Null = no pending reset link or already consumed.
    /// 10-minute TTL; single-use; stored as hash only — the raw token is never persisted, mirroring
    /// MagicLinkTokenHash. Deliberately separate from the shared OtpCode table used by the "otp"
    /// delivery method: embedding that 6-digit, human-typeable code in a URL is the exact weakness
    /// this field replaces for the magic-link path (leaks via browser history / Referer / proxy logs).
    /// </summary>
    [MaxLength(64)]
    public string? PasswordResetTokenHash { get; set; }

    /// <summary>
    /// Expiry UTC for the password-reset magic-link token (10 min from generation).
    /// </summary>
    public DateTime? PasswordResetTokenExpiry { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEnd { get; set; }

    /// <summary>
    /// When the password was last changed, used for password expiry enforcement.
    /// Set when password is first created or changed.
    /// </summary>
    public DateTime? PasswordLastChanged { get; set; }

    /// <summary>
    /// URL to the admin's profile image (avatar)
    /// </summary>
    [MaxLength(500)]
    public string? ProfileImageUrl { get; set; }

    /// <summary>
    /// When the username was last changed, used for cooldown enforcement (e.g., 30-day cooldown).
    /// </summary>
    public DateTime? UsernameLastChanged { get; set; }

    // 2FA/MFA Fields
    public bool IsTwoFactorEnabled { get; set; }

    [MaxLength(100)]
    public string? TwoFactorSecret { get; set; }

    /// <summary>
    /// JSON-serialized list of hashed backup codes
    /// </summary>
    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    /// <summary>
    /// Hashed last used 2FA code to prevent replay attacks
    /// </summary>
    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }

    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    // ===== CUSTOMIZATION =====

    /// <summary>
    /// Per-admin dashboard preferences (theme, layout, compact mode, etc.).
    /// Versioned JSON blob. Loaded with admin record during auth — no extra JOIN.
    /// Overrides validated against tenant's AllowedAdminSettingsJson path whitelist.
    /// </summary>
    [MaxLength(10000)]
    public string? AdminSettingsJson { get; set; }

    /// <summary>
    /// Set to true when a DSR Restriction request is active for this admin.
    /// When true, non-essential data processing (analytics, profiling) must stop.
    /// Managed by IdentityUserDataRestrictor via DSR workflow.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    // Navigation
    public virtual Tenant? Tenant { get; set; }
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
    public virtual ICollection<AdminUserGroup> AdminUserGroups { get; set; } = [];

    // ─── Transient: Group Restrictions (not persisted) ─────────────
    // Populated by GetWithRolesAsync for ExtractTokenData to merge.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public List<(
        string PermissionCode,
        string RestrictedFieldsJson
    )> GroupRestrictions
    { get; set; } = [];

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

    public void UpdateAdminSettings(string? adminSettingsJson)
    {
        AdminSettingsJson = adminSettingsJson;
    }

    /// <summary>
    /// Wave 4. Records that this admin is being deleted, so modules holding a cross-module pointer at
    /// it — today only CustomFields, for <c>UserReference</c>/<c>EntityReference</c> values — can clear
    /// that pointer. Call IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <see cref="User.RaiseDeletedEvent"/> for why that ordering is what makes the event atomic with
    /// the delete, and why the entity-type key lives here rather than at the call site.
    ///
    /// <para>
    /// <c>TenantId</c> is nullable on this type — a platform admin has none — and the event carries it
    /// through as null rather than substituting anything. The clearing side does not filter on tenant,
    /// so a platform admin's references are cleared exactly like a tenant admin's.
    /// </para>
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(new Core.Domain.Events.EntityDeletedEvent(
            "identity.admin", Id, TenantId, wasSoftDeleted));
}

