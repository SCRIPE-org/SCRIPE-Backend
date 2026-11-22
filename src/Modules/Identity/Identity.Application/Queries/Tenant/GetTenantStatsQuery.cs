using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get dashboard statistics for a tenant.</summary>
public sealed record GetTenantStatsQuery(string TenantId) : IQuery<Result<TenantStatsResponse>>;
