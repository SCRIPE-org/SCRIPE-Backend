using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Create a new webhook subscription. Secret is auto-generated.
/// </summary>
public sealed record CreateWebhookSubscriptionCommand(
    string Url,
    string? Description,
    string[] Events,
    bool IncludeChildren = false,
    int MaxRetries = 3,
    int MaxConsecutiveFailures = 10
) : ICommand<WebhookSubscriptionResponse>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.Webhooks.Enabled";
}

/// <summary>
/// Update an existing webhook subscription.
/// </summary>
public sealed record UpdateWebhookSubscriptionCommand(
    string Id,
    string? Url,
    string? Description,
    string[]? Events,
    bool? IncludeChildren,
    int? MaxRetries,
    int? MaxConsecutiveFailures
) : ICommand;

/// <summary>
/// Hard-delete a webhook subscription and all its delivery logs.
/// </summary>
public sealed record DeleteWebhookSubscriptionCommand(string Id) : ICommand;

/// <summary>
/// Toggle a webhook subscription active/inactive.
/// Re-activating resets the consecutive failure counter.
/// </summary>
public sealed record ToggleWebhookSubscriptionCommand(string Id) : ICommand;

/// <summary>
/// Rotate the HMAC signing secret. Moves current → PreviousSecret (24h grace).
/// </summary>
public sealed record RotateWebhookSecretCommand(string Id) : ICommand<WebhookSubscriptionResponse>;

/// <summary>
/// Send a synchronous test ping to a specific subscription.
/// </summary>
public sealed record TestWebhookSubscriptionCommand(string Id)
    : ICommand<Core.Application.Abstractions.WebhookTestResult>;
