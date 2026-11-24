using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Hubs;

/// <summary>
/// SignalR hub for real-time notification delivery.
/// Uses strongly-typed client interface for compile-time safety.
/// Clients auto-join a user-specific group on connect (from JWT sub claim).
/// Mirrors AuditHub architecture.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub<INotificationHubClient>
{
    private readonly ILogger<NotificationHub> _logger;
    private readonly INotificationService _notificationService;

    public NotificationHub(
        ILogger<NotificationHub> logger,
        INotificationService notificationService
    )
    {
        _logger = logger;
        _notificationService = notificationService;
    }

    /// <summary>
    /// On connect: auto-join user-specific group and push current unread count.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            // Auto-join user group
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId.Value}");
            _logger.LogDebug(
                "NotificationHub: {ConnectionId} joined user group {UserId}",
                Context.ConnectionId,
                userId.Value
            );

            // Push current tenant-scoped unread count immediately
            var tenantId = GetTenantId();
            var count = await _notificationService.GetUnreadCountAsync(userId.Value, tenantId);
            await Clients.Caller.UnreadCountUpdated(count);
        }

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// On disconnect: leave user group.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (userId.HasValue)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{userId.Value}");
            _logger.LogDebug(
                "NotificationHub: {ConnectionId} left user group {UserId}",
                Context.ConnectionId,
                userId.Value
            );
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Extract user ID from JWT claims.
    /// The JWT uses ClaimTypes.NameIdentifier (full URI), not short-form "sub" or "nameid".
    /// </summary>
    private Guid? GetUserId()
    {
        var claim = Context
            .User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
            ?.Value;
        return Guid.TryParse(claim, out var id) ? id : null;
    }

    private Guid? GetTenantId()
    {
        var claim = Context.User?.FindFirst("tenantId")?.Value;
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
