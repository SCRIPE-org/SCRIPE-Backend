using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Strongly-typed SignalR client interface for the NotificationHub.
/// Mirrors IAuditHubClient for compile-time safety.
/// </summary>
public interface INotificationHubClient
{
    /// <summary>
    /// Push a new notification to the connected client in real-time.
    /// </summary>
    Task ReceiveNotification(NotificationPushDto dto);

    /// <summary>
    /// Update the unread count badge on the client.
    /// </summary>
    Task UnreadCountUpdated(int count);
}
