using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>Explicit authoring commands for the existing blackout aggregate.</summary>
public sealed record CreateBlackoutCommand(string ResourceId, string TimeZoneId, DateTime StartLocal, DateTime EndLocal, bool HardBlock, string Reason)
    : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

public sealed record UpdateBlackoutCommand(string Id, string TimeZoneId, DateTime StartLocal, DateTime EndLocal, bool HardBlock, string Reason, long ExpectedVersion)
    : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

public sealed record DeleteBlackoutCommand(string Id, long ExpectedVersion) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Blackouts:"];
}

/// <summary>Explicit authoring commands for the existing maintenance-block aggregate.</summary>
public sealed record CreateMaintenanceBlockCommand(string ResourceId, string TimeZoneId, DateTime StartLocal, DateTime EndLocal, bool HardBlock, string Reason)
    : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}

public sealed record UpdateMaintenanceBlockCommand(string Id, string TimeZoneId, DateTime StartLocal, DateTime EndLocal, bool HardBlock, string Reason, long ExpectedVersion)
    : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}

public sealed record DeleteMaintenanceBlockCommand(string Id, long ExpectedVersion) : ICommand, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["MaintenanceBlocks:"];
}
