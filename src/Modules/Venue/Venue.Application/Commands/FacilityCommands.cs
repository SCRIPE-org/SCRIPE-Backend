using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>Create a new facility inside a venue (same-module parent, real FK).</summary>
/// <summary>
/// Represents the CreateFacilityCommand type.
/// </summary>
public sealed record CreateFacilityCommand(
    string VenueProfileId,
    string Code,
    string Name,
    string? Description
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}

/// <summary>Update an existing facility. VenueProfileId is immutable — a facility does not get re-parented.</summary>
/// <summary>
/// Represents the UpdateFacilityCommand type.
/// </summary>
public sealed record UpdateFacilityCommand(string Id, string Code, string Name, string? Description)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "facilities" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>FacilitiesController</c>.
    /// Known limitation: <see cref="Description"/> is unconditionally assigned by the handler
    /// (no <c>!= null</c> guard), so omitting it clears it rather than leaving it untouched --
    /// same accepted trade-off established across update command handlers.
    /// </summary>
    public string RestrictableResource => "facilities";
}

/// <summary>Delete a facility (soft delete). Blocked while it still owns any resource profile.</summary>
/// <summary>
/// Represents the DeleteFacilityCommand type.
/// </summary>
public sealed record DeleteFacilityCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Facilities:"];
}
