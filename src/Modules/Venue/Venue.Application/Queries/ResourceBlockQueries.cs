using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>All block lists are explicitly resource-scoped so scope filtering precedes paging/counts.</summary>
/// <summary>
/// Represents the GetBlackoutsQuery type.
/// </summary>
public sealed record GetBlackoutsQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Represents the GetBlackoutByIdQuery type.
/// </summary>
public sealed record GetBlackoutByIdQuery(string Id)
    : IQuery<Result<ResourceBlockResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Represents the GetMaintenanceBlocksQuery type.
/// </summary>
public sealed record GetMaintenanceBlocksQuery(string ResourceId, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ResourceBlockListResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>
/// Represents the GetMaintenanceBlockByIdQuery type.
/// </summary>
public sealed record GetMaintenanceBlockByIdQuery(string Id)
    : IQuery<Result<ResourceBlockResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
