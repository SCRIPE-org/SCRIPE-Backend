using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace FacilityOperations.Application.Commands;

/// <summary>Create a new facility inside a venue (same-module parent, real FK).</summary>
public sealed record CreateFacilityCommand(
    string VenueProfileId,
    string Code,
    string Name,
    string? Description
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}

/// <summary>Update an existing facility. VenueProfileId is immutable — a facility does not get re-parented.</summary>
public sealed record UpdateFacilityCommand(
    string Id,
    string Code,
    string Name,
    string? Description
) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}

/// <summary>Delete a facility (soft delete). Blocked while it still owns any resource profile.</summary>
public sealed record DeleteFacilityCommand(string Id) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}
