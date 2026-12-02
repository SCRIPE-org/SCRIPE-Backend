using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get a tenant by encrypted ID.</summary>
public sealed record GetTenantByIdQuery(string Id) : IQuery<Result<TenantResponse>>;
