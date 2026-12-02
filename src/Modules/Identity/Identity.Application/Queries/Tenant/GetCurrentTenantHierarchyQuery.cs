using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get the current user's tenant and its children as a flat list.</summary>
public sealed record GetCurrentTenantHierarchyQuery(string? Search = null)
    : IQuery<Result<List<TenantTreeNode>>>;
