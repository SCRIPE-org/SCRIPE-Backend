using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get full tenant hierarchy tree.</summary>
public sealed record GetTenantHierarchyQuery(string? RootTenantId = null)
    : IQuery<Result<List<TenantTreeNode>>>;
