using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Application.Commands;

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
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}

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
) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}

/// <summary>Delete a resource profile (soft delete).</summary>
public sealed record DeleteFacilityResourceProfileCommand(string Id) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}
