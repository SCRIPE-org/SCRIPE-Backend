using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// IP-based access control policy rule.
/// Supports CIDR notation for network ranges.
///
/// Evaluation order:
/// 1. Tenant-specific rules (highest priority)
/// 2. Platform-wide rules
/// 3. Default: Allow (if no rules match)
/// </summary>
public class IpPolicy : AuditableEntity<Guid>
{
    /// <summary>
    /// Human-readable policy name (e.g., "Block China", "Allow Office VPN").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// IP address or CIDR range (e.g., "192.168.1.0/24", "10.0.0.1").
    /// </summary>
    public string IpRange { get; set; } = string.Empty;

    /// <summary>
    /// Action to take when this rule matches.
    /// </summary>
    public IpPolicyAction Action { get; set; } = IpPolicyAction.Block;

    /// <summary>
    /// Optional: country code filter (ISO 3166-1 alpha-2).
    /// When set, the rule applies to all IPs from this country.
    /// </summary>
    public string? CountryCode { get; set; }

    /// <summary>
    /// Tenant scope. Null = platform-wide rule.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Rule priority (lower number = higher priority).
    /// </summary>
    public int Priority { get; set; } = 100;

    /// <summary>
    /// Whether this rule is currently active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Optional expiration date for temporary rules.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Reason for the policy (audit trail).
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Number of times this rule has been matched.
    /// </summary>
    public long HitCount { get; set; } = 0;

    /// <summary>
    /// Last time this rule was matched.
    /// </summary>
    public DateTime? LastHitAt { get; set; }
}
