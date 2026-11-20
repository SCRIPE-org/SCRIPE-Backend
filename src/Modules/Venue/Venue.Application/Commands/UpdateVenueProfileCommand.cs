using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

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
    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";

    /// <inheritdoc />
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
