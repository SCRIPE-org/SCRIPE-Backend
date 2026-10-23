using Core.Application.Abstractions;
using Core.Application.Common;

namespace Analytics.Application.Commands.Events;

/// <summary>
/// Command to track an analytics event.
/// </summary>
public sealed record TrackEventCommand(
    string EventName,
    string? UserId,
    string? TenantId,
    string? MetadataJson
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Analytics.Enabled";
}
