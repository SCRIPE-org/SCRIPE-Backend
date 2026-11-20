using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get branding settings for current user's tenant.</summary>
public sealed record GetCurrentTenantBrandingQuery() : IQuery<Result<PublicTenantBrandingDto>>;
