using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant Settings - Configurable options for a tenant.
/// One-to-one relationship with Tenant.
/// </summary>
public class TenantSettings : AuditableEntity<Guid>
{
    /// <summary>
    /// The tenant these settings belong to
    /// </summary>
    public Guid TenantId { get; set; }

    // ===== QUOTA SETTINGS =====
    
    /// <summary>
    /// Maximum admins allowed (-1 = unlimited)
    /// </summary>
    public int MaxAdmins { get; set; } = -1;

    /// <summary>
    /// Maximum roles allowed (-1 = unlimited)
    /// </summary>
    public int MaxRoles { get; set; } = -1;

    /// <summary>
    /// Maximum sub-tenants allowed (-1 = unlimited)
    /// </summary>
    public int MaxSubTenants { get; set; } = -1;

    // ===== SECURITY SETTINGS =====

    /// <summary>
    /// Minimum password length
    /// </summary>
    public int PasswordMinLength { get; set; } = 8;

    /// <summary>
    /// Require uppercase letter in password
    /// </summary>
    public bool PasswordRequireUppercase { get; set; } = true;

    /// <summary>
    /// Require number in password
    /// </summary>
    public bool PasswordRequireNumber { get; set; } = true;

    /// <summary>
    /// Require special character in password
    /// </summary>
    public bool PasswordRequireSpecial { get; set; } = false;

    /// <summary>
    /// Days until password expires (null = never)
    /// </summary>
    public int? PasswordExpiryDays { get; set; }

    /// <summary>
    /// Failed login attempts before lockout
    /// </summary>
    public int LoginLockoutThreshold { get; set; } = 5;

    /// <summary>
    /// Lockout duration in minutes
    /// </summary>
    public int LoginLockoutMinutes { get; set; } = 15;

    /// <summary>
    /// Require 2FA for all admins
    /// </summary>
    public bool Require2FA { get; set; } = false;

    // ===== AUDIT SETTINGS =====

    /// <summary>
    /// Days to keep audit logs
    /// </summary>
    public int AuditRetentionDays { get; set; } = 90;

    /// <summary>
    /// Enable audit logging
    /// </summary>
    public bool AuditEnabled { get; set; } = true;

    // ===== BRANDING SETTINGS =====

    /// <summary>
    /// Tenant logo URL
    /// </summary>
    [MaxLength(500)]
    public string? LogoUrl { get; set; }

    /// <summary>
    /// Primary theme color (hex)
    /// </summary>
    [MaxLength(20)]
    public string? PrimaryColor { get; set; }

    /// <summary>
    /// Company display name (for branding)
    /// </summary>
    [MaxLength(200)]
    public string? CompanyName { get; set; }

    // ===== NAVIGATION =====
    public virtual Tenant Tenant { get; set; } = null!;
}
