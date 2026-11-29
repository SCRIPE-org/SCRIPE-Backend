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
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
    public string[] CachePrefixesToInvalidate => ["FacilityResourceProfiles:"];
}
