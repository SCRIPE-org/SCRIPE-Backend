using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;

namespace Contacts.Application.Queries;

/// <summary>
/// Get organizationProfiles with pagination
/// </summary>
public sealed record GetOrganizationProfilesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? ContactId = null
) : IQuery<Result<PagedResult<OrganizationProfileListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Get organizationProfile by ID — cached for 10 minutes
/// </summary>
public sealed record GetOrganizationProfileByIdQuery(Guid Id)
    : IQuery<Result<OrganizationProfileResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"OrganizationProfiles:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Contacts.Enabled";
}
