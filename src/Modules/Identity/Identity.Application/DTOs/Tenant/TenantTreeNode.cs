namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant hierarchy tree node
/// Id is nullable to support "System" pseudo-tenant for Super Admin transfer
/// </summary>
public sealed record TenantTreeNode
{
    public string? Id { get; init; }
    public required string Name { get; init; }
    public required string Code { get; init; }
    public int Level { get; init; }
    public bool IsActive { get; init; }
    public string? Description { get; init; }
    public string? ParentId { get; init; }
    public string? EditionName { get; init; }
    public DateTime? EditionEndDate { get; init; }
    public bool IsSuspended { get; init; }
    public string? SuspensionType { get; init; }
    public string? SuspensionReason { get; init; }
    public string? SubscriptionStatus { get; init; }
    public IReadOnlyList<TenantTreeNode> Children { get; init; } = [];
}
