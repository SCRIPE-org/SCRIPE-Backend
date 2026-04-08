using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Configurable data retention policy per entity type, per tenant.
/// Enforced by RetentionEnforcementJob (daily background job).
///
/// Rules:
/// - Platform owner sets defaults (TenantId = null)
/// - Tenant can override with STRICTER policy (never looser)
/// - Compliance mapping: GDPR data minimization, SOX 7-year, HIPAA 6-year
/// </summary>
public class RetentionPolicy : AuditableEntity<Guid>
{
    /// <summary>
    /// Entity type this policy applies to (e.g., "AuditLog", "User", "Invoice").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string EntityType { get; set; } = string.Empty;

    /// <summary>
    /// Tenant this policy belongs to. Null = platform-wide default.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Number of days to retain data before applying the action.
    /// Examples: 2555 (7 years for SOX audit), 730 (2 years for users), 365 (1 year for logs).
    /// </summary>
    public int RetentionDays { get; set; }

    /// <summary>
    /// Action to take when retention period expires.
    /// </summary>
    public RetentionAction Action { get; set; } = RetentionAction.Archive;

    /// <summary>
    /// Human-readable description/reason for this policy.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Whether this policy is currently active and enforced.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Compliance framework this policy satisfies (e.g., "GDPR", "SOX", "HIPAA").
    /// </summary>
    [MaxLength(50)]
    public string? ComplianceFramework { get; set; }
}
