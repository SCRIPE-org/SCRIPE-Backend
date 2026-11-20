using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get children of a specific tenant.</summary>
public sealed record GetTenantChildrenQuery(string ParentTenantId, string? Search = null)
    : IQuery<Result<List<TenantTreeNode>>>;
