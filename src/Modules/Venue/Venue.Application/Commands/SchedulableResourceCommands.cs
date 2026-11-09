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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}

/// <summary>Update an existing schedulable resource. FacilityResourceProfileId is immutable.</summary>
/// <summary>
/// Represents the UpdateSchedulableResourceCommand type.
/// </summary>
public sealed record UpdateSchedulableResourceCommand(
    string Id,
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
) : ICommand, IRequireFeature, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "schedulableresources" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>SchedulableResourcesController</c>. Known limitations: <see cref="Description"/> and
    /// <see cref="NamedUnitLabel"/> are unconditionally assigned by the handler (no
    /// <c>!= null</c> guard), so omitting either clears it rather than leaving it untouched --
    /// same accepted trade-off established across update command handlers.
    /// <see cref="UnitCount"/> is force-zeroed by the handler whenever <see cref="IsComposite"/>
    /// is true, so a restricted-but-zero-sent <c>UnitCount</c> on a composite resource is
    /// indistinguishable from "not sent" -- same accepted-limitation shape, not a bug.
    /// </summary>
    public string RestrictableResource => "schedulableresources";
}

/// <summary>Delete a schedulable resource (soft delete). Blocked while it still has children.</summary>
/// <summary>
/// Represents the DeleteSchedulableResourceCommand type.
/// </summary>
public sealed record DeleteSchedulableResourceCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}

/// <summary>
/// Publish a schedulable resource for operational scheduling. Fails with the full unmet
/// checklist (every blocker, not just the first) when any Slice A prerequisite is unmet — see
/// <see cref="Queries.PublicationChecklistReport"/>. This is operational publication only;
/// commercial-booking readiness depends on CatalogPricing (Slice C), not modeled here.
/// </summary>
public sealed record PublishSchedulableResourceCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["SchedulableResources:"];
}
