using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Gets a single maintenance block by encrypted identifier.</summary>
public sealed record GetMaintenanceBlockByIdQuery(string Id)
    : IQuery<Result<ResourceBlockResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
