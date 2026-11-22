using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// Create a new venue profile for an OrganizationCore Site (cross-module id, validated
/// fail-closed via <c>ISiteReader</c> — no cross-module FK).
/// </summary>
public sealed record CreateVenueProfileCommand(
    string SiteId,
    string Code,
    string Name,
    string? Description,
    bool? EnableGuestExperience = null,
    bool? ExposeCancellationToGuests = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];
}
