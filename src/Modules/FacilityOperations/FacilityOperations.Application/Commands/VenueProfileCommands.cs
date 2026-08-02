using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace FacilityOperations.Application.Commands;

/// <summary>
/// Create a new venue profile for an OrganizationCore Site (cross-module id, validated
/// fail-closed via <c>ISiteReader</c> — no cross-module FK).
/// </summary>
public sealed record CreateVenueProfileCommand(
    string SiteId,
    string Code,
    string Name,
    string? Description
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];
}

/// <summary>
/// Update an existing venue profile. SiteId is immutable after creation — a venue does not
/// get re-parented to a different site.
/// </summary>
public sealed record UpdateVenueProfileCommand(
    string Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive
) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];
}

/// <summary>
/// Delete a venue profile (soft delete). Blocked while it still owns any non-deleted
/// <c>Facility</c> — deleting the parent silently would strand child aggregates.
/// </summary>
public sealed record DeleteVenueProfileCommand(string Id) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];
}
