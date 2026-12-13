using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get partyOrganizations with pagination
/// </summary>
public sealed record GetPartyOrganizationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? PartyId = null
) : IQuery<Result<PagedResult<PartyOrganizationListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}

/// <summary>
/// Get partyOrganization by ID — cached for 10 minutes
/// </summary>
public sealed record GetPartyOrganizationByIdQuery(Guid Id)
    : IQuery<Result<PartyOrganizationResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"PartyOrganizations:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
