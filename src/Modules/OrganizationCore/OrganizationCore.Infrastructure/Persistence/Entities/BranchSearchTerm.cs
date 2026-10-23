namespace OrganizationCore.Infrastructure.Persistence.Entities;

/// <summary>
/// OrganizationCore-owned, tenant-scoped candidate gram for a branch's normalized display name.
/// This projection is maintained in the branch save transaction and is never shared with another module.
/// </summary>
public sealed class BranchSearchTerm
{
    public Guid BranchId { get; set; }
    public Guid? TenantId { get; set; }
    public int ProfileVersion { get; set; }
    public string Term { get; set; } = string.Empty;
}
