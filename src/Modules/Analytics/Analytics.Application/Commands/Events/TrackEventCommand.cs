using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Analytics.Application.Commands.Events;

/// <summary>
/// Command to track an analytics event.
/// </summary>
[IdempotencyExempt(
    "Append-only telemetry/metric: High-frequency analytics event tracking with append-only semantics"
)]
public sealed record TrackEventCommand(
    string EventName,
    string? UserId,
    string? TenantId,
    string? MetadataJson
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Analytics.Enabled";
}
