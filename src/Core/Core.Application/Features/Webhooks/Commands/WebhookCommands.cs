using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.DTOs;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Create a new webhook subscription. Secret is auto-generated.
/// </summary>
public sealed record CreateWebhookSubscriptionCommand(
    string Url,
    string? Description,
    string[] Events,
    string Scope = "tenant_only",
    int MaxRetries = 3,
    int MaxConsecutiveFailures = 10
) : IRequest<Result<WebhookSubscriptionResponse>>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Communication.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Update an existing webhook subscription.
/// </summary>
public sealed record UpdateWebhookSubscriptionCommand(
    string Id,
    string? Url,
    string? Description,
    string[]? Events,
    string? Scope,
    int? MaxRetries,
    int? MaxConsecutiveFailures
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Hard-delete a webhook subscription and all its delivery logs.
/// </summary>
public sealed record DeleteWebhookSubscriptionCommand(string Id) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Toggle a webhook subscription active/inactive.
/// Re-activating resets the consecutive failure counter.
/// </summary>
public sealed record ToggleWebhookSubscriptionCommand(string Id) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Rotate the HMAC signing secret. Moves current → PreviousSecret (24h grace).
/// </summary>
public sealed record RotateWebhookSecretCommand(string Id) : IRequest<Result<WebhookSubscriptionResponse>>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Send a synchronous test ping to a specific subscription.
/// </summary>
public sealed record TestWebhookSubscriptionCommand(string Id)
    : IRequest<Result<Core.Application.Abstractions.WebhookTestResult>>;

/// <summary>
/// Replay a single dead-lettered delivery log.
/// Resets status to Pending and sets NextRetryAt to now.
/// </summary>
public sealed record ReplayDeadLetterCommand(string LogId) : IRequest<Result>;

/// <summary>
/// Replay all dead-lettered delivery logs for a specific subscription.
/// </summary>
public sealed record ReplayAllDeadLettersCommand(string SubscriptionId) : IRequest<Result>;

/// <summary>
/// Bulk toggle (pause/resume) all webhook subscriptions.
/// Used for maintenance mode.
/// </summary>
public sealed record BulkToggleWebhooksCommand(bool IsActive) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}
