using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Administrator entity representing a platform or tenant-level administrator account.
/// Implements aggregate root behavior for identity management and security controls.
/// </summary>
public partial class User : AggregateRoot<Guid>, IConcurrencyAwareEntity
{
    /// <summary>The administrator's first name.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? FirstName { get; set; }

    /// <summary>The administrator's last name.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? LastName { get; set; }

    /// <summary>The administrator's contact phone number.</summary>
    [AuditRedacted]
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Email address for receiving system emails, notifications, and account setup links.
    /// Required and unique per tenant.
    /// </summary>
    [AuditRedacted]
    [Required]
    [MaxLength(200)]
    public string Email { get; set; } = null!;

    /// <summary>Unique login username.</summary>
    [AuditRedacted]
    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    /// <summary>Cryptographic hash of the administrator's password.</summary>
    [AuditRedacted]
    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    /// <summary>
    /// The tenant this admin belongs to.
    /// Null indicates a platform-level system administrator with cross-tenant access.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Indicates if this admin is a super administrator with system-wide privileges across all tenants.
    /// Valid when <see cref="TenantId"/> is null.
    /// </summary>
    public bool IsSuperAdmin { get; set; }

    /// <summary>
    /// Whether this admin is protected from deletion, demotion, or ownership transfer.
    /// </summary>
    public bool IsProtected { get; set; }

    /// <summary>
    /// Cached flag indicating this is the last remaining super administrator in the tenant.
    /// Used to prevent accidental lockout of the tenant's administrative access.
    /// </summary>
    public bool IsLastSuperAdminInTenant { get; set; }

    /// <summary>
    /// Records the specific reason an administrator account was deactivated.
    /// </summary>
    [MaxLength(50)]
    public string? DeactivationReason { get; set; }

    /// <summary>
    /// Whether the admin has completed initial account activation and established credentials.
    /// </summary>
    public bool IsAccountActivated { get; set; }

    /// <summary>
    /// When true, the administrator must change their password upon their next successful login.
    /// </summary>
    public bool MustChangePassword { get; set; }

    /// <summary>SHA-256 hash of the one-time account activation token.</summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? AccountSetupTokenHash { get; set; }

    /// <summary>Expiry timestamp for the account setup token.</summary>
    public DateTime? AccountSetupTokenExpiry { get; set; }

    /// <summary>Number of failed validation attempts against the current setup token.</summary>
    public int AccountSetupTokenFailedAttempts { get; set; }

    /// <summary>SHA-256 hash of the one-time magic link authentication token.</summary>
    [AuditRedacted]
    [MaxLength(64)]
    public string? MagicLinkTokenHash { get; set; }

    /// <summary>Expiry UTC timestamp for the magic link token.</summary>
    public DateTime? MagicLinkTokenExpiry { get; set; }

    /// <summary>SHA-256 hash of the one-time password reset token.</summary>
    [AuditRedacted]
    [MaxLength(64)]
    public string? PasswordResetTokenHash { get; set; }

    /// <summary>Expiry UTC timestamp for the password reset token.</summary>
    public DateTime? PasswordResetTokenExpiry { get; set; }

    /// <summary>Timestamp of the most recent successful login.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Number of consecutive failed login attempts since last success.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Timestamp until which the account is locked out from login attempts.</summary>
    public DateTime? LockoutEnd { get; set; }

    /// <summary>Timestamp of when the password was last changed.</summary>
    public DateTime? PasswordLastChanged { get; set; }

    /// <summary>URL to the administrator's profile image or avatar.</summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? ProfileImageUrl { get; set; }

    /// <summary>Timestamp of when the username was last changed for cooldown policy enforcement.</summary>
    public DateTime? UsernameLastChanged { get; set; }

    /// <summary>Indicates whether two-factor authentication (TOTP) is enforced for this account.</summary>
    public bool IsTwoFactorEnabled { get; set; }

    /// <summary>Base32 encoded or encrypted (<c>$tfa1$</c>) secret key used for TOTP code generation.</summary>
    [AuditRedacted]
    [MaxLength(512)]
    public string? TwoFactorSecret { get; set; }

    /// <summary>JSON-serialized list of hashed one-time backup recovery codes.</summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    /// <summary>Cryptographic hash of the last successfully consumed 2FA code to prevent replay.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }

    /// <summary>Timestamp of when the last 2FA code was verified.</summary>
    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    /// <summary>
    /// When true (set after an administrative MFA reset), forces the administrator through
    /// MFA enrollment on next login regardless of whether the tenant enforces global Require2FA.
    /// </summary>
    public bool RequireMfaReEnrollment { get; set; }

    /// <summary>
    /// Per-admin dashboard and interface preference overrides stored as a JSON document.
    /// </summary>
    [AuditRedacted]
    [MaxLength(10000)]
    public string? AdminSettingsJson { get; set; }

    /// <summary>Unique enterprise staff / employee code (e.g. #SCR-ADM-001).</summary>
    [MaxLength(50)]
    public string? StaffCode { get; set; }

    /// <summary>Enterprise administrative biography and role summary.</summary>
    [MaxLength(1000)]
    public string? Bio { get; set; }

    /// <summary>Organization or department affiliation display name.</summary>
    [MaxLength(150)]
    public string? ClubAffiliation { get; set; }

    /// <summary>Active operational campus or organizational branch name.</summary>
    [MaxLength(150)]
    public string? ActiveBranchName { get; set; }

    /// <summary>Operational availability status for B2B escalation and routing.</summary>
    public bool IsAvailableForOperations { get; set; } = true;

    /// <summary>
    /// Indicates whether a Data Subject Request (DSR) restriction is active for this user.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    /// <summary>Associated tenant navigation property.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Collection of administrative role assignments for this admin.</summary>
    public virtual ICollection<UserRole> UserRoles { get; set; } = [];

    /// <summary>Collection of administrative user group memberships for this admin.</summary>
    public virtual ICollection<UserGroupMembership> UserGroupMemberships { get; set; } = [];

    /// <summary>
    /// Transient group restriction rules populated during authorization token generation.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyCollection<(
        string PermissionCode,
        string RestrictedFieldsJson
    )> GroupRestrictions { get; set; } = [];

    /// <summary>
    /// Active, non-revoked, non-expired temporary permission codes granted via Vacation Delegation
    /// or emergency Break-Glass elevation, populated during role-graph hydration.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<string> ActiveDelegatedPermissions { get; set; } = [];

    /// <summary>
    /// Active, non-revoked, non-expired ScopeGrant records hydrated for BoundGrant evaluation.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<ScopeGrant> ActiveScopeGrants { get; set; } = [];

    /// <summary>
    /// Active, non-revoked, non-expired OperationalScopeGrant records hydrated for OrgConstraintSet binding.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<OperationalScopeGrant> ActiveOperationalScopeGrants { get; set; } = [];

    /// <summary>
    /// Earliest future UTC boundary at which an active delegation expires or a scheduled delegation
    /// starts, used to cap permission-cache TTL so temporary grants never outlive their window.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public DateTime? NearestDelegationBoundaryUtc { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
