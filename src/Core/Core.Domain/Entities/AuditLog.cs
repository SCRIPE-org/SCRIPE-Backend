using System.ComponentModel.DataAnnotations;

namespace Core.Domain.Entities;

/// <summary>
/// Audit log entry - tracks all system activity.
/// Used for: Security auditing, compliance, analytics, debugging.
///
/// Two types of events:
/// 1. API Requests - HTTP requests to endpoints
/// 2. Entity Changes - CRUD operations on entities
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Type of audit event: Request, Login, Logout, Create, Update, Delete, Error
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string EventType { get; set; } = null!;

    /// <summary>
    /// HTTP method (GET, POST, PUT, DELETE) for request events
    /// </summary>
    [MaxLength(10)]
    public string? HttpMethod { get; set; }

    /// <summary>
    /// API endpoint path (e.g., /api/users/123)
    /// </summary>
    [MaxLength(500)]
    public string? Endpoint { get; set; }

    /// <summary>
    /// Entity type affected (e.g., User, CustomerAccount, Role)
    /// </summary>
    [MaxLength(100)]
    public string? EntityType { get; set; }

    /// <summary>
    /// Entity ID affected (encrypted format for security)
    /// </summary>
    [MaxLength(100)]
    public string? EntityId { get; set; }

    /// <summary>
    /// JSON snapshot of old values (for updates/deletes)
    /// </summary>
    public string? OldValues { get; set; }

    /// <summary>
    /// JSON snapshot of new values (for creates/updates)
    /// </summary>
    public string? NewValues { get; set; }

    /// <summary>
    /// Properties that were changed (comma-separated)
    /// </summary>
    [MaxLength(1000)]
    public string? ChangedProperties { get; set; }

    /// <summary>
    /// User ID who performed the action (null for anonymous)
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Tenant context when the action was performed (null for system-level actions).
    /// Used for scoping audit logs per tenant in dashboard and audit views.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Username who performed the action
    /// </summary>
    [MaxLength(100)]
    public string? Username { get; set; }

    /// <summary>
    /// Whether the user was a user
    /// </summary>
    public bool IsOperationalUser { get; set; }

    /// <summary>
    /// Client IP address
    /// </summary>
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent / device info
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// Correlation ID for request tracing
    /// </summary>
    [MaxLength(50)]
    public string? CorrelationId { get; set; }

    /// <summary>
    /// HTTP status code returned
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    /// Request duration in milliseconds
    /// </summary>
    public long? DurationMs { get; set; }

    /// <summary>
    /// Whether the operation was successful
    /// </summary>
    public bool IsSuccess { get; set; } = true;

    /// <summary>
    /// Error message if operation failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp of the event (UTC)
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Additional metadata (JSON)
    /// </summary>
    public string? Metadata { get; set; }

    /// <summary>
    /// Module that generated this audit event (e.g., "Identity", "Entitlements").
    /// Auto-detected from the API endpoint or entity namespace.
    /// Used for filtering and partitioning audit logs per module.
    /// </summary>
    [MaxLength(50)]
    public string? ModuleTag { get; set; }
}

/// <summary>
/// Audit event types
/// </summary>
public static class AuditEventTypes
{
    public const string Request = "Request";
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string TokenRefresh = "TokenRefresh";
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Delete = "Delete";
    public const string Error = "Error";
    public const string AccessDenied = "AccessDenied";
    public const string PasswordChange = "PasswordChange";
    public const string AccountLocked = "AccountLocked";
    public const string AccountUnlocked = "AccountUnlocked";

    // Permission and Role Management Events
    public const string RoleAssigned = "RoleAssigned";
    public const string RoleUnassigned = "RoleUnassigned";
    public const string PermissionGranted = "PermissionGranted";
    public const string PermissionRevoked = "PermissionRevoked";
    public const string ScopeChanged = "ScopeChanged";
    public const string TenantAccess = "TenantAccess";
    public const string HierarchyAccess = "HierarchyAccess";

    // Security Events
    public const string TwoFactorEnabled = "TwoFactorEnabled";
    public const string TwoFactorDisabled = "TwoFactorDisabled";
    public const string TwoFactorVerified = "TwoFactorVerified";
    public const string BackupCodeUsed = "BackupCodeUsed";
    public const string SessionRevoked = "SessionRevoked";
    public const string PrivilegeEscalationAttempt = "PrivilegeEscalationAttempt";
    public const string PasswordReset = "PasswordReset";
    public const string PasswordExpired = "PasswordExpired";
    public const string UserImpersonation = "UserImpersonation";
    public const string PasswordChanged = "PasswordChanged";
    public const string UserStatusChanged = "UserStatusChanged";
    public const string TenantPermissionsUpdated = "TenantPermissionsUpdated";
    public const string BulkUserDelete = "BulkUserDelete";
    public const string BulkUserStatusUpdate = "BulkUserStatusUpdate";
    public const string ProfileUpdated = "ProfileUpdated";
    public const string BackupCodesRegenerated = "BackupCodesRegenerated";
    public const string AllSessionsRevoked = "AllSessionsRevoked";

    /// <summary>Audit event emitted when reuse of a rotated refresh token triggers full session revocation.</summary>
    public const string RefreshTokenReuseDetected = "RefreshTokenReuseDetected";

    /// <summary>Audit event emitted when a principal completes account activation setup.</summary>
    public const string AccountActivated = "AccountActivated";

    /// <summary>Audit event emitted when an operator initiates a password reset link for another user.</summary>
    public const string UserPasswordResetInitiated = "UserPasswordResetInitiated";

    /// <summary>Audit event emitted when an operator resets MFA for another user.</summary>
    public const string TwoFactorResetByUser = "TwoFactorResetByUser";

    /// <summary>Audit event emitted when an SSO-only tenant owner or platform operator uses break-glass local recovery.</summary>
    public const string BreakGlassLocalLoginUsed = "BreakGlassLocalLoginUsed";

    /// <summary>Audit event emitted when a local password login attempt is denied by SSO-only policy.</summary>
    public const string BreakGlassLocalLoginDenied = "BreakGlassLocalLoginDenied";

    /// <summary>Audit event emitted when periodic DNS ownership revalidation detects a transient mismatch.</summary>
    public const string TenantDomainRevalidationFailed = "TenantDomainRevalidationFailed";

    /// <summary>Audit event emitted when a custom domain loses verified status after exhausting its DNS grace period.</summary>
    public const string TenantDomainDeactivatedDnsLoss = "TenantDomainDeactivatedDnsLoss";

    /// <summary>Audit event emitted when an operational user unlocks a customer account.</summary>
    public const string CustomerAccountUnlockedByUser = "CustomerAccountUnlockedByUser";

    // Guardian Protection Events
    public const string GuardianUserDeleteBlocked = "GuardianUserDeleteBlocked";
    public const string GuardianUserTransferBlocked = "GuardianUserTransferBlocked";
    public const string GuardianUserDemoteBlocked = "GuardianUserDemoteBlocked";
    public const string GuardianUserDeactivateBlocked = "GuardianUserDeactivateBlocked";
    public const string GuardianRoleDeleteBlocked = "GuardianRoleDeleteBlocked";
    public const string GuardianRolePermissionBlocked = "GuardianRolePermissionBlocked";
    public const string GuardianTenantCreated = "GuardianTenantCreated";

    /// <summary>Audit event emitted when deletion of a protected internal tenant is blocked.</summary>
    public const string GuardianTenantDeleteBlocked = "GuardianTenantDeleteBlocked";

    /// <summary>Audit event emitted when deactivation of a protected internal tenant is blocked.</summary>
    public const string GuardianTenantDeactivateBlocked = "GuardianTenantDeactivateBlocked";

    /// <summary>Audit event emitted when direct permission mutation on a protected internal tenant is blocked.</summary>
    public const string GuardianTenantPermissionsBlocked = "GuardianTenantPermissionsBlocked";

    // Tenant Cascade Events
    public const string BulkTenantCascadeDelete = "BulkTenantCascadeDelete";

    // Passkey / WebAuthn Events
    public const string PasskeyRegistered = "PasskeyRegistered";
    public const string PasskeyRemoved = "PasskeyRemoved";
    public const string BiometricSudoVerified = "BiometricSudoVerified";

    // QR Login Events
    public const string QrSessionCreated = "QrSessionCreated";
    public const string QrSessionApproved = "QrSessionApproved";
    public const string QrSessionRejected = "QrSessionRejected";

    /// <summary>Permanent rollout reconciliation marker for commercial tenant security-policy permissions (exempt from archival/purge).</summary>
    public const string SecurityPolicyRollout = "Identity.SecurityPolicyRollout";
}
