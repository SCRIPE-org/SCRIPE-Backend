using Core.Application.Abstractions;
using Core.Application.Common;
using ResourceSchedulingBooking.Application.DTOs;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>All block lists are explicitly resource-scoped so scope filtering precedes paging/counts.</summary>
public sealed record GetBlackoutsQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

public sealed record GetBlackoutByIdQuery(string Id) : IQuery<Result<ResourceBlockResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

public sealed record GetMaintenanceBlocksQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

public sealed record GetMaintenanceBlockByIdQuery(string Id) : IQuery<Result<ResourceBlockResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
