using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Get parties with pagination
/// </summary>
public sealed record GetPartiesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Type = null,
    string? SortBy = null
) : IQuery<Result<PagedResult<PartyListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}

/// <summary>
/// Get party by ID — cached for 10 minutes
/// </summary>
public sealed record GetPartyByIdQuery(Guid Id)
    : IQuery<Result<PartyResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"Parties:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "PartyKernel.Enabled";
}
