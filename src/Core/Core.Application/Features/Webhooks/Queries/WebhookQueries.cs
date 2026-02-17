using Core.Application.DTOs;
using Core.Application.Messaging;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Get paginated webhook subscriptions with optional search and status filter.
/// </summary>
public sealed record GetWebhookSubscriptionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<WebhookSubscriptionListResponse>;

/// <summary>
/// Get a single webhook subscription by encrypted ID (includes full detail).
/// </summary>
public sealed record GetWebhookSubscriptionByIdQuery(string Id)
    : IQuery<WebhookSubscriptionResponse>;

/// <summary>
/// Get paginated delivery logs for a specific subscription.
/// </summary>
public sealed record GetWebhookDeliveryLogsQuery(
    string SubscriptionId,
    int Page = 1,
    int PageSize = 20,
    bool? IsSuccess = null
) : IQuery<WebhookDeliveryLogListResponse>;

/// <summary>
/// Get the catalog of all available webhook event types.
/// </summary>
public sealed record GetAvailableWebhookEventsQuery() : IQuery<IReadOnlyList<WebhookEventTypeItem>>;
