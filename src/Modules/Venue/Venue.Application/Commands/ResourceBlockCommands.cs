using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>Explicit authoring commands for the existing blackout aggregate.</summary>
/// <summary>
/// Represents the CreateBlackoutCommand type.
/// </summary>
public sealed record CreateBlackoutCommand(
    string ResourceId,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    string Reason
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

/// <summary>
/// Represents the UpdateBlackoutCommand type.
/// </summary>
public sealed record UpdateBlackoutCommand(
    string Id,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    string Reason,
    long ExpectedVersion,
    byte[] RowVersion = default!
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

/// <summary>
/// Represents the DeleteBlackoutCommand type.
/// </summary>
public sealed record DeleteBlackoutCommand(
    string Id,
    long ExpectedVersion,
    byte[] RowVersion = default!
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

/// <summary>Explicit authoring commands for the existing maintenance-block aggregate.</summary>
/// <summary>
/// Represents the CreateMaintenanceBlockCommand type.
/// </summary>
public sealed record CreateMaintenanceBlockCommand(
    string ResourceId,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    string Reason
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}

/// <summary>
/// Represents the UpdateMaintenanceBlockCommand type.
/// </summary>
public sealed record UpdateMaintenanceBlockCommand(
    string Id,
    string TimeZoneId,
    DateTime StartLocal,
    DateTime EndLocal,
    bool HardBlock,
    string Reason,
    long ExpectedVersion,
    byte[] RowVersion = default!
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}

/// <summary>
/// Represents the DeleteMaintenanceBlockCommand type.
/// </summary>
public sealed record DeleteMaintenanceBlockCommand(
    string Id,
    long ExpectedVersion,
    byte[] RowVersion = default!
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}
