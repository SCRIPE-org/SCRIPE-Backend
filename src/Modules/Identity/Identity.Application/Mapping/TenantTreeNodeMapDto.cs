using AstraFlow.Mapper;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="TenantTreeNode"/> hierarchy items.
/// </summary>
public sealed class TenantTreeNodeMapDto
{
    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string? Id { get; set; }

    /// <summary>Gets or sets the tenant name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the tenant code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the hierarchy depth level.</summary>
    public int Level { get; set; }

    /// <summary>Gets or sets whether the tenant is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the tenant description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the encrypted parent tenant identifier.</summary>
    public string? ParentId { get; set; }

    /// <summary>Gets or sets the active edition name.</summary>
    public string? EditionName { get; set; }

    /// <summary>Gets or sets the edition expiration timestamp in UTC.</summary>
    [AstraValueConverter(typeof(TenantTreeMaps), nameof(TenantTreeMaps.IdentityNullableDateTime))]
    public DateTime? EditionEndDate { get; set; }

    /// <summary>Gets or sets whether the tenant is suspended.</summary>
    public bool IsSuspended { get; set; }

    /// <summary>Gets or sets the suspension type label.</summary>
    public string? SuspensionType { get; set; }

    /// <summary>Gets or sets the suspension reason.</summary>
    public string? SuspensionReason { get; set; }

    /// <summary>Gets or sets the workspace classification (<c>Customer</c> or <c>Internal</c>).</summary>
    public string TenantKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the mapped child hierarchy nodes.</summary>
    [AstraValueConverter(typeof(TenantTreeMaps), nameof(TenantTreeMaps.IdentityChildren))]
    public IReadOnlyList<TenantTreeNode> Children { get; set; } = [];
}
