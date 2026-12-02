using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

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
    int MaxConcurrentUsage,
    BookingSlotPolicyInput? SlotPolicy = null,
    string? ImageUrl = null,
    string? PhotoMetadata = null
) : ICommand, IRequireFeature, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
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
