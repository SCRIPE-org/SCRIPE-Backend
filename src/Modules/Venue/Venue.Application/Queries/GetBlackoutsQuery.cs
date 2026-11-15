using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>All block lists are explicitly resource-scoped so scope filtering precedes paging and counts.</summary>
public sealed record GetBlackoutsQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
