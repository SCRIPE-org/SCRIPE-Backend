using System.ComponentModel.DataAnnotations;
using Identity.Domain.Events;

namespace Identity.Domain.Entities;

/// <summary>
/// Admin aggregate root.
/// Contains core creation and assignment behaviors plus domain events.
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

    /// <summary>
    /// Domain factory for admin creation.
    /// Keeps invariant and creation defaults close to the aggregate root.
    /// </summary>
    public static Admin Create(
        Guid id,
        string username,
        string passwordHash,
        string email,
        Guid? tenantId,
        bool isAccountActivated,
        bool mustChangePassword,
        string? firstName = null,
        string? lastName = null,
        string? phoneNumber = null,
        string? notes = null,
        string? accountSetupTokenHash = null,
        DateTime? accountSetupTokenExpiry = null,
        DateTime? passwordLastChanged = null
    )
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Admin id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Username is required.", nameof(username));
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        var admin = new Admin
        {
            Id = id,
            Username = username,
            PasswordHash = passwordHash,
            Email = email,
            TenantId = tenantId,
            IsSuperAdmin = tenantId == null,
            IsActive = true,
            IsAccountActivated = isAccountActivated,
            MustChangePassword = mustChangePassword,
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phoneNumber,
            Notes = notes,
            AccountSetupTokenHash = accountSetupTokenHash,
            AccountSetupTokenExpiry = accountSetupTokenExpiry,
            PasswordLastChanged = passwordLastChanged,
            CreatedAt = DateTime.UtcNow,
        };

        admin.AddDomainEvent(new AdminCreatedEvent(admin.Id, admin.Username, admin.Email));
        return admin;
    }

    /// <summary>
    /// Domain behavior for assigning a role to this admin.
    /// </summary>
    public void AssignRole(Guid roleId, Guid? tenantId, bool inheritToChildren = true)
    {
        if (roleId == Guid.Empty)
            throw new ArgumentException("Role id cannot be empty.", nameof(roleId));
        if (AdminRoles.Any(r => r.RoleId == roleId && r.TenantId == tenantId && r.IsActive))
            return;

        AdminRoles.Add(
            new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = Id,
                RoleId = roleId,
                TenantId = tenantId,
                InheritToChildren = inheritToChildren,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            }
        );

        AddDomainEvent(new AdminRoleAssignedEvent(Id, roleId, tenantId));
    }

    /// <summary>
    /// Domain behavior for assigning a user group to this admin.
    /// </summary>
    public void AssignUserGroup(Guid userGroupId)
    {
        if (userGroupId == Guid.Empty)
            throw new ArgumentException("User group id cannot be empty.", nameof(userGroupId));
        if (AdminUserGroups.Any(g => g.UserGroupId == userGroupId && g.IsActive))
            return;

        AdminUserGroups.Add(
            new AdminUserGroup
            {
                Id = Guid.NewGuid(),
                AdminId = Id,
                UserGroupId = userGroupId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            }
        );

        AddDomainEvent(new AdminUserGroupAssignedEvent(Id, userGroupId));
    }
}
