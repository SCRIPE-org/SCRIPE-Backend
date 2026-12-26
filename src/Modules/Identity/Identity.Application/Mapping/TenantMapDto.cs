using AstraFlow.Mapper;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Tenant"/> detail records.
/// </summary>
public sealed class TenantMapDto
{
    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the tenant name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the tenant code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted parent tenant identifier.</summary>
    public string? ParentTenantId { get; set; }

    /// <summary>Gets or sets the parent tenant display name.</summary>
    public string? ParentTenantName { get; set; }

    /// <summary>Gets or sets the tenant hierarchy level.</summary>
    public int HierarchyLevel { get; set; }

    /// <summary>Gets or sets the tenant description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the tenant address.</summary>
    public string? Address { get; set; }

    /// <summary>Gets or sets whether the tenant is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets whether the tenant is suspended.</summary>
    public bool IsSuspended { get; set; }

    /// <summary>Gets or sets the suspension type label.</summary>
    public string? SuspensionType { get; set; }

    /// <summary>Gets or sets the suspension reason.</summary>
    public string? SuspensionReason { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(TenantMaps), nameof(TenantMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the direct child tenant count.</summary>
    public int ChildCount { get; set; }

    /// <summary>Gets or sets the assigned operational user count.</summary>
    public int UserCount { get; set; }

    /// <summary>Gets or sets the active edition name.</summary>
    public string? EditionName { get; set; }

    /// <summary>Gets or sets the edition expiration timestamp in UTC.</summary>
    [AstraValueConverter(typeof(TenantMaps), nameof(TenantMaps.IdentityNullableDateTime))]
    public DateTime? EditionEndDate { get; set; }

    /// <summary>Gets or sets the primary domain name.</summary>
    public string? PrimaryDomain { get; set; }

    /// <summary>Gets or sets the configured domain count.</summary>
    public int DomainCount { get; set; }

    /// <summary>Gets or sets the ISO country code.</summary>
    public string? CountryCode { get; set; }

    /// <summary>Gets or sets the tenant IANA timezone identifier.</summary>
    public string? TimeZone { get; set; }

    /// <summary>Gets or sets the workspace classification (<c>Customer</c> or <c>Internal</c>).</summary>
    public string TenantKind { get; set; } = string.Empty;
}
