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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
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
    bool IsActive,
    bool? EnableGuestExperience = null,
    bool? ExposeCancellationToGuests = null
) : ICommand, IRequireFeature, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "venueprofiles" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>VenueProfilesController</c>.
    /// Known limitation: <see cref="Description"/> is unconditionally assigned by the handler
    /// (no <c>!= null</c> guard), so omitting it clears it rather than leaving it untouched --
    /// same accepted trade-off established across update command handlers.
    /// </summary>
    public string RestrictableResource => "venueprofiles";
}

/// <summary>
/// Delete a venue profile (soft delete). Blocked while it still owns any non-deleted
/// <c>Facility</c> — deleting the parent silently would strand child aggregates.
/// </summary>
public sealed record DeleteVenueProfileCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["VenueProfiles:"];
}
