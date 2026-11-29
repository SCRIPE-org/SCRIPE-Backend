using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// Authoring command for updating an existing maintenance block window with optimistic concurrency.
/// </summary>
public sealed record UpdateMaintenanceBlockCommand(
    string Id,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    string Reason,
    long ExpectedVersion,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or initializes the ambient idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the cache key prefixes invalidated when this command succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}
