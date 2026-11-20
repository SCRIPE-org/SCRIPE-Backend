using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get settings for a specific tenant (system admin view).</summary>
public sealed record GetTenantSettingsQuery(string TenantId)
    : IQuery<Result<TenantSettingsResponse>>;
