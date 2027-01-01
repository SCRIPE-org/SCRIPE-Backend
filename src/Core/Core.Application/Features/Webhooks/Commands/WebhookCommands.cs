using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Idempotency;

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
    int MaxConsecutiveFailures = 10,
    string? Name = null,
    string? Environment = null,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    int TimeoutSeconds = 30,
    string RetryBackoffStrategy = "Exponential",
    int InitialRetryDelaySeconds = 10,
    int MaxRetryDelaySeconds = 1800,
    bool DeadLetterEnabled = true,
    bool SubscribeAllEvents = false,
    string[]? Tags = null,
    bool AlertingEnabled = false,
    int AlertFailureRatePercent = 5,
    int AlertWindowMinutes = 15
)
    : ICommand<WebhookSubscriptionResponse>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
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
    int? MaxConsecutiveFailures,
    string? Name = null,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    int? TimeoutSeconds = null,
    string? RetryBackoffStrategy = null,
    int? InitialRetryDelaySeconds = null,
    int? MaxRetryDelaySeconds = null,
    bool? DeadLetterEnabled = null,
    bool? SubscribeAllEvents = null,
    string[]? Tags = null,
    bool? AlertingEnabled = null,
    int? AlertFailureRatePercent = null,
    int? AlertWindowMinutes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];

    /// <summary>Primary FLS resource key enforced on webhook subscription updates.</summary>
    public string RestrictableResource => "webhooks";

    /// <summary>
    /// Unions <c>"webhooks"</c> and <c>"integrations"</c> FLS restrictions to match
    /// frontend <c>useWebhookRestrictedFields</c> and backend read-path enforcement.
    /// </summary>
    public IReadOnlyList<string> RestrictableResources => ["webhooks", "integrations"];
}

/// <summary>
/// Hard-delete a webhook subscription and all its delivery logs.
/// </summary>
public sealed record DeleteWebhookSubscriptionCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Toggle a webhook subscription active/inactive.
/// Re-activating resets the consecutive failure counter.
/// </summary>
public sealed record ToggleWebhookSubscriptionCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Rotate the HMAC signing secret. Moves current → PreviousSecret (24h grace).
/// </summary>
public sealed record RotateWebhookSecretCommand(string Id)
    : ICommand<WebhookSubscriptionResponse>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}

/// <summary>
/// Send a synchronous test ping (or optional registered sample event) to a specific subscription.
/// </summary>
public sealed record TestWebhookSubscriptionCommand(string Id, string? EventType = null)
    : ICommand<Core.Application.Abstractions.WebhookTestResult>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Replay a single dead-lettered delivery log.
/// Resets status to Pending and sets NextRetryAt to now.
/// </summary>
public sealed record ReplayDeadLetterCommand(string LogId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Replay all dead-lettered delivery logs for a specific subscription.
/// </summary>
public sealed record ReplayAllDeadLettersCommand(string SubscriptionId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Bulk toggle (pause/resume) all webhook subscriptions.
/// Used for maintenance mode.
/// </summary>
public sealed record BulkToggleWebhooksCommand(bool IsActive)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
    public string[] CachePrefixesToInvalidate => ["WebhookSubscription:"];
}
