using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityProvider;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Get paginated list of identity providers for the current user's tenant scope.
/// </summary>
public sealed record GetIdentityProvidersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<IdentityProviderListResponse>>>
{
    /// <summary>Explicit tenant scope (platform admin tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }
}
