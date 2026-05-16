using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Core.Application.Common;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Get paginated webhook subscriptions with optional search and status filter.
/// </summary>
public sealed record GetWebhookSubscriptionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IRequest<Result<WebhookSubscriptionListResponse>>;

/// <summary>
/// Get a single webhook subscription by encrypted ID (includes full detail).
/// </summary>
public sealed record GetWebhookSubscriptionByIdQuery(string Id)
    : IRequest<Result<WebhookSubscriptionResponse>>;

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
) : IRequest<Result<WebhookDeliveryLogListResponse>>;

/// <summary>
/// Get the catalog of all available webhook event types.
/// </summary>
public sealed record GetAvailableWebhookEventsQuery() : IRequest<Result<IReadOnlyList<WebhookEventTypeItem>>>;

/// <summary>
/// Get delivery analytics for a specific webhook subscription.
/// </summary>
public sealed record GetWebhookAnalyticsQuery(
    string SubscriptionId,
    int Days = 30
) : IRequest<Result<WebhookAnalyticsResponse>>;

/// <summary>
/// Get paginated dead-lettered delivery logs for a subscription.
/// </summary>
public sealed record GetWebhookDeadLettersQuery(
    string SubscriptionId,
    int Page = 1,
    int PageSize = 20
) : IRequest<Result<WebhookDeliveryLogListResponse>>;

/// <summary>
/// Get system-wide webhook health summary.
/// </summary>
public sealed record GetWebhookHealthSummaryQuery() : IRequest<Result<WebhookHealthSummaryResponse>>;
