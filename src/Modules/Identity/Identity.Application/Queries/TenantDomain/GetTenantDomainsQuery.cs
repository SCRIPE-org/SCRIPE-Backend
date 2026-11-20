using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.TenantDomain;

/// <summary>
/// Query to get all domains for a tenant.
/// </summary>
public sealed record GetTenantDomainsQuery(string TenantId)
    : IQuery<Result<TenantDomainsListResponse>>;
