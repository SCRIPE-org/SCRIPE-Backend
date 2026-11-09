using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Create a new resource profile inside a facility. Operating-policy fields are all optional at
/// creation — a profile can exist in Draft-equivalent state before its operating policy and
/// usage types are configured; the publication checklist (ResourceSchedulingBooking) is what
/// requires them before a schedulable resource referencing this profile may publish.
/// </summary>
public sealed record CreateFacilityResourceProfileCommand(
    string FacilityId,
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
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}

/// <summary>Update an existing resource profile. FacilityId is immutable — a profile does not get re-parented.</summary>
/// <summary>
/// Represents the UpdateFacilityResourceProfileCommand type.
/// </summary>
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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Venue.Enabled";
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

/// <summary>Delete a resource profile (soft delete).</summary>
/// <summary>
/// Represents the DeleteFacilityResourceProfileCommand type.
/// </summary>
public sealed record DeleteFacilityResourceProfileCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}
