namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant hierarchy tree node
/// Id is nullable to support "System" pseudo-tenant for Super Admin transfer
/// </summary>
public sealed record TenantTreeNode
{
    /// <summary>Gets the encrypted tenant identifier, or null for the system root node.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the display name of the tenant.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the unique short tenant code.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the depth level in the tenant hierarchy tree (0 for root).</summary>
    public int Level { get; init; }

    /// <summary>Gets a value indicating whether the tenant is active.</summary>
    public bool IsActive { get; init; }

    /// <summary>Gets the optional tenant description.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the encrypted identifier of the parent tenant, if any.</summary>
    public string? ParentId { get; init; }

    /// <summary>Gets or sets the display name of the tenant's active edition.</summary>
    public string? EditionName { get; init; }

    /// <summary>Gets the UTC expiration date of the current edition subscription.</summary>
    public DateTime? EditionEndDate { get; init; }

    /// <summary>Gets a value indicating whether the tenant is currently suspended.</summary>
    public bool IsSuspended { get; init; }

    /// <summary>Gets the suspension classification (e.g., Suspended or Canceled).</summary>
    public string? SuspensionType { get; init; }

    /// <summary>Gets the administrative reason recorded for suspension or cancellation.</summary>
    public string? SuspensionReason { get; init; }

    /// <summary>Gets or sets the tenant subscription status at login time.</summary>
    public string? SubscriptionStatus { get; init; }

    /// <summary>Gets the workspace classification (<c>Customer</c> or <c>Internal</c>).</summary>
    public string? TenantKind { get; init; }

    /// <summary>Gets the list of direct child tenant nodes in the hierarchy.</summary>
    public IReadOnlyList<TenantTreeNode> Children { get; init; } = [];
}
