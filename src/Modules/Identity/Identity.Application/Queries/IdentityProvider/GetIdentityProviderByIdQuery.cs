using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityProvider;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Get identity provider by encrypted ID.
/// </summary>
public sealed record GetIdentityProviderByIdQuery(string Id)
    : IQuery<Result<IdentityProviderResponse>>
{
    /// <summary>Explicit tenant scope (platform admin tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }
}
