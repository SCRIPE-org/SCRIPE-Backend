using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Resolve tenant branding by domain or code for pre-authentication display.
/// Anonymous — no authentication required.
/// </summary>
public sealed record ResolveTenantByDomainQuery(
    string? DomainName = null,
    string? Code = null,
    string? Page = null
) : IQuery<Result<PublicTenantBrandingDto>>, IPreAuthRlsRequest;
