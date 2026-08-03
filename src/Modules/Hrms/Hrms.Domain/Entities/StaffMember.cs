using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Staff business profile. Owned by HRMS, tenant-scoped. Links to an Identity
/// actor by stable ID only (no cross-module FK/navigation).
/// </summary>
public class StaffMember : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Optional stable link to an Identity Admin or User aggregate; null until access is
    /// needed. Identity is a different module, so this is a plain Guid reference only --
    /// never an EF navigation/FK (rule 9). Validated tenant-scoped via IAdminReader/
    /// IUserReader before persistence (F-18 fold-in; see PartyKernel's LinkedAdminId/
    /// LinkedUserId under F-18b for the identical pattern).
    /// </summary>
    public Guid? IdentityUserId { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string? Email { get; set; }
    public string? JobTitle { get; set; }
    public new bool IsActive { get; set; }
}
