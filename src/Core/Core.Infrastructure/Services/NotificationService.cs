using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Notification service implementation.
/// Persists notifications and broadcasts via SignalR.
/// Mirrors AuditService — uses scoped DbContext via IServiceScopeFactory.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<NotificationHub, INotificationHubClient> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IServiceScopeFactory scopeFactory,
        IHubContext<NotificationHub, INotificationHubClient> hubContext,
        ILogger<NotificationService> logger
    )
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task SendAsync(
        string title,
        string body,
        NotificationType type,
        NotificationTarget target,
        Guid? userId = null,
        Guid? tenantId = null,
        NotificationCategory category = NotificationCategory.General,
        string? actionUrl = null,
        string? metadataJson = null,
        CancellationToken ct = default
    )
    {
        if (target == NotificationTarget.User && userId.HasValue)
        {
            var notification = new UserNotification
            {
                Id = Guid.NewGuid(),
                UserId = userId.Value,
                TenantId = tenantId,
                Title = title,
                Body = body,
                Type = type,
                Category = category,
                ActionUrl = actionUrl,
                MetadataJson = metadataJson,
                IsRead = false,
                CreatedAt = DateTime.UtcNow,
            };

            // Persist via scoped DbContext
            await using var scope = _scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<INotificationDbContext>();
            dbContext.UserNotifications.Add(notification);
            await dbContext.SaveChangesAsync(ct);

            // Push via SignalR to user-specific group
            var pushDto = new NotificationPushDto(
                notification.Id,
                notification.Title,
                notification.Body,
                notification.Type.ToString(),
                notification.Category.ToString(),
                notification.ActionUrl,
                notification.CreatedAt
            );

            try
            {
                await _hubContext
                    .Clients.Group($"user_{userId.Value}")
                    .ReceiveNotification(pushDto);

                // Also update unread count
                var count = await dbContext.UserNotifications.CountAsync(
                    n => n.UserId == userId.Value && !n.IsRead,
                    ct
                );
                await _hubContext.Clients.Group($"user_{userId.Value}").UnreadCountUpdated(count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to push notification via SignalR to user {UserId}",
                    userId.Value
                );
            }

            _logger.LogInformation(
                "Notification persisted and pushed: {Title} → User {UserId}",
                title,
                userId.Value
            );
        }
        // TODO: Role/Tenant/Broadcast targeting in future iteration
    }

    /// <inheritdoc />
    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<INotificationDbContext>();
        return await dbContext.UserNotifications.CountAsync(
            n => n.UserId == userId && !n.IsRead,
            ct
        );
    }
}
