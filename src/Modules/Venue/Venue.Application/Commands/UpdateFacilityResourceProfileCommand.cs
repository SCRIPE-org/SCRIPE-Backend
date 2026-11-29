using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>Update an existing resource profile. FacilityId is immutable — a profile does not get re-parented.</summary>
public sealed record UpdateFacilityResourceProfileCommand(
    string Id,
    string Code,
    string Name,
    string? Description,
    string ResourceKindCode,
    string? TimeZoneId,
    OperatingDays Days,
    TimeOnly? OpensAt,
    TimeOnly? ClosesAt,
    int SetupBufferMinutes,
    int CleanupBufferMinutes,
    IReadOnlyList<UsageTypeInput> UsageTypes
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
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "facilityresourceprofiles" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>FacilityResourceProfilesController</c>. Known limitations: <see cref="Description"/>
    /// is unconditionally assigned by the handler (no <c>!= null</c> guard), so omitting it
    /// clears it rather than leaving it untouched -- same accepted trade-off established across
    /// update command handlers. <see cref="UsageTypes"/> is a structured
    /// collection of entries -- reflection only sees this top-level property name, not the
    /// fields inside each entry, so a restriction targeting a field nested inside a usage-type
    /// entry is not enforceable through this mechanism today.
    /// </summary>
    public string RestrictableResource => "facilityresourceprofiles";
}
