using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get settings for the current user's tenant (self-service).</summary>
public sealed record GetCurrentTenantSettingsQuery() : IQuery<Result<TenantSettingsResponse>>;
