namespace Core.Application.DTOs;

/// <summary>
/// Paged envelope returned by <c>GET /api/v1/webhooks/deliveries/recent</c>.
/// </summary>
public sealed record WebhookRecentDeliveryListResponse(
    IReadOnlyList<WebhookRecentDeliveryDto> Items,
    int TotalCount
);
