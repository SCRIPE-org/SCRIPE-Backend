using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
/// Department entity
/// </summary>
public class Department : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid BranchId { get; set; }
    public virtual Branch BranchNavigation { get; set; } = null!;
    public Guid? ParentDepartmentId { get; set; }
    public virtual Department? ParentDepartmentNavigation { get; set; }
}
