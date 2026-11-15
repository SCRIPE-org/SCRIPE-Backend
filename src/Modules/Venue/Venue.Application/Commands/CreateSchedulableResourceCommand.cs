using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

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
    int MaxConcurrentUsage,
    BookingSlotPolicyInput? SlotPolicy = null,
    string? ImageUrl = null,
    string? PhotoMetadata = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}
