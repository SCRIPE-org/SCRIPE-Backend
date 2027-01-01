using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Get paginated webhook subscriptions with optional search and status filter.
/// </summary>
public sealed record GetWebhookSubscriptionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? Environment = null
) : IQuery<Result<WebhookSubscriptionListResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get a single webhook subscription by encrypted ID (includes full detail).
/// </summary>
public sealed record GetWebhookSubscriptionByIdQuery(string Id)
    : IQuery<Result<WebhookSubscriptionResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get paginated delivery logs for a specific subscription.
/// Enhanced with DeliveryStatus filter.
/// </summary>
public sealed record GetWebhookDeliveryLogsQuery(
    string SubscriptionId,
    int Page = 1,
    int PageSize = 20,
    bool? IsSuccess = null,
    DeliveryStatus? Status = null
) : IQuery<Result<WebhookDeliveryLogListResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get the catalog of all available webhook event types.
/// </summary>
public sealed record GetAvailableWebhookEventsQuery()
    : IQuery<Result<IReadOnlyList<WebhookEventTypeItem>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get delivery analytics for a specific webhook subscription.
/// </summary>
public sealed record GetWebhookAnalyticsQuery(string SubscriptionId, int Days = 30)
    : IQuery<Result<WebhookAnalyticsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get paginated dead-lettered delivery logs for a subscription.
/// </summary>
public sealed record GetWebhookDeadLettersQuery(
    string SubscriptionId,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<WebhookDeliveryLogListResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}

/// <summary>
/// Get webhook health for the selected platform or tenant context.
/// </summary>
public sealed record GetWebhookHealthSummaryQuery()
    : IQuery<Result<WebhookHealthSummaryResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";
}
