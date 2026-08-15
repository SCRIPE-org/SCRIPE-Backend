using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>
/// Create a new schedulable resource against a FacilityOperations resource profile
/// (cross-module id, validated fail-closed via <c>IFacilityResourceProfileReader</c>).
/// A composite resource (<paramref name="IsComposite"/> true) has no capacity policy of its
/// own — <paramref name="MaxConcurrentUsage"/>/<paramref name="AllocationMode"/> are ignored for
/// composite resources.
/// </summary>
public sealed record CreateSchedulableResourceCommand(
    string FacilityResourceProfileId,
    string Name,
    string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    string? NamedUnitLabel,
    int UnitCount,
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}

/// <summary>Update an existing schedulable resource. FacilityResourceProfileId is immutable.</summary>
public sealed record UpdateSchedulableResourceCommand(
    string Id,
    string Name,
    string? Description,
    string? ParentSchedulableResourceId,
    bool IsComposite,
    string? NamedUnitLabel,
    int UnitCount,
    ResourceAllocationMode AllocationMode,
    int MaxConcurrentUsage
) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}

/// <summary>Delete a schedulable resource (soft delete). Blocked while it still has children.</summary>
public sealed record DeleteSchedulableResourceCommand(string Id) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}

/// <summary>
/// Publish a schedulable resource for operational scheduling. Fails with the full unmet
/// checklist (every blocker, not just the first) when any Slice A prerequisite is unmet — see
/// <see cref="Queries.PublicationChecklistReport"/>. This is operational publication only;
/// commercial-booking readiness depends on CatalogPricing (Slice C), not modeled here.
/// </summary>
public sealed record PublishSchedulableResourceCommand(string Id) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}
