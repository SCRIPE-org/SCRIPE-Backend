using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Gets paginated maintenance blocks scoped to a schedulable resource.</summary>
public sealed record GetMaintenanceBlocksQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
