using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:N Time-bounded Acting-As delegation, Succession custody rule, or Emergency Break-Glass elevation record.
/// </summary>
public class UserDelegation : AuditableEntity<Guid>
{
    /// <summary>Optional tenant scope for tenant-scoped delegations.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Principal administrator granting or requesting the delegation.</summary>
    public Guid PrincipalAdminId { get; set; }

    /// <summary>Navigation property to the principal administrator.</summary>
    public virtual global::Identity.Domain.Entities.User? PrincipalAdmin { get; set; }

    /// <summary>Target delegate administrator receiving temporary authority or custody.</summary>
    public Guid DelegateAdminId { get; set; }

    /// <summary>Display name of the delegate administrator for fast projection.</summary>
    [MaxLength(150)]
    public string DelegateDisplayName { get; set; } = string.Empty;

    /// <summary>Delegation classification (VacationActingAs, SuccessionCustody, BreakGlass).</summary>
    [Required]
    [MaxLength(64)]
    public string DelegationType { get; set; } = "VacationActingAs";

    /// <summary>JSON array of delegated permission scopes.</summary>
    [MaxLength(2000)]
    public string GrantedScopesJson { get; set; } = "[]";

    /// <summary>Mandatory audit justification for delegation or break-glass elevation.</summary>
    [Required]
    [MaxLength(500)]
    public string Justification { get; set; } = string.Empty;

    /// <summary>UTC start timestamp when the delegation becomes active.</summary>
    public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>UTC expiration timestamp when the delegation automatically terminates.</summary>
    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddDays(7);

    /// <summary>UTC timestamp when the delegation was manually revoked, if applicable.</summary>
    public DateTime? RevokedAtUtc { get; set; }
}
