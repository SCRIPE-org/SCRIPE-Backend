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
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IServiceScopeFactory scopeFactory,
        IHubContext<NotificationHub, INotificationHubClient> hubContext,
        IIdEncryptionService idEncryption,
        ILogger<NotificationService> logger
    )
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _idEncryption = idEncryption;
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
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<INotificationDbContext>();

        switch (target)
        {
            case NotificationTarget.User when userId.HasValue:
                if (!await dbContext.IsRecipientInTenantScopeAsync(userId.Value, tenantId, ct))
                {
                    _logger.LogWarning(
                        "Notification skipped because the recipient is outside the requested tenant scope."
                    );
                    break;
                }

                await PersistAndPushAsync(
                    dbContext,
                    userId.Value,
                    title,
                    body,
                    type,
                    category,
                    tenantId,
                    actionUrl,
                    metadataJson,
                    ct
                );
                _logger.LogInformation(
                    "Notification sent: {Title} → User {UserId}",
                    title,
                    userId.Value
                );
                break;

            case NotificationTarget.Role when userId.HasValue:
                // userId here carries the RoleId for role-targeted notifications
                var roleUserIds = await dbContext.GetUserIdsByRoleAsync(userId.Value, tenantId, ct);
                foreach (var uid in roleUserIds)
                    await PersistAndPushAsync(
                        dbContext,
                        uid,
                        title,
                        body,
                        type,
                        category,
                        tenantId,
                        actionUrl,
                        metadataJson,
                        ct
                    );
                _logger.LogInformation(
                    "Notification sent: {Title} → Role {RoleId} ({Count} users)",
                    title,
                    userId.Value,
                    roleUserIds.Count
                );
                break;

            case NotificationTarget.Tenant when tenantId.HasValue:
                var tenantUserIds = await dbContext.GetUserIdsByTenantAsync(tenantId.Value, ct);
                foreach (var uid in tenantUserIds)
                    await PersistAndPushAsync(
                        dbContext,
                        uid,
                        title,
                        body,
                        type,
                        category,
                        tenantId,
                        actionUrl,
                        metadataJson,
                        ct
                    );
                _logger.LogInformation(
                    "Notification sent: {Title} → Tenant {TenantId} ({Count} users)",
                    title,
                    tenantId.Value,
                    tenantUserIds.Count
                );
                break;

            case NotificationTarget.Broadcast:
                var allUserIds = tenantId.HasValue
                    ? await dbContext.GetUserIdsByTenantAsync(tenantId.Value, ct)
                    : await dbContext.GetAllUserIdsAsync(ct);
                foreach (var uid in allUserIds)
                    await PersistAndPushAsync(
                        dbContext,
                        uid,
                        title,
                        body,
                        type,
                        category,
                        tenantId,
                        actionUrl,
                        metadataJson,
                        ct
                    );
                _logger.LogInformation(
                    "Notification broadcast: {Title} → {Count} users",
                    title,
                    allUserIds.Count
                );
                break;

            default:
                _logger.LogWarning(
                    "Notification skipped — unsupported target {Target} or missing IDs",
                    target
                );
                break;
        }
    }

    private async Task PersistAndPushAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        string title,
        string body,
        NotificationType type,
        NotificationCategory category,
        Guid? tenantId,
        string? actionUrl,
        string? metadataJson,
        CancellationToken ct
    )
    {
        var notification = new UserNotification
        {
            Id = Guid.NewGuid(),
            UserId = targetUserId,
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

        dbContext.UserNotifications.Add(notification);
        await dbContext.SaveChangesAsync(ct);

        // Push via SignalR
        var pushDto = new NotificationPushDto(
            _idEncryption.Encrypt(notification.Id),
            notification.Title,
            notification.Body,
            notification.Type.ToString(),
            notification.Category.ToString(),
            notification.ActionUrl,
            notification.CreatedAt
        );

        try
        {
            await _hubContext.Clients.Group($"user_{targetUserId}").ReceiveNotification(pushDto);

            var count = await dbContext.UserNotifications.CountAsync(
                n => n.UserId == targetUserId && !n.IsRead,
                ct
            );
            await _hubContext.Clients.Group($"user_{targetUserId}").UnreadCountUpdated(count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to push notification via SignalR to user {UserId}",
                targetUserId
            );
        }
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
