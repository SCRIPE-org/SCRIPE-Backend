using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Hubs;

/// <summary>
/// SignalR hub for real-time notification delivery.
/// Uses strongly-typed client interface for compile-time safety.
/// Clients auto-join a tenant-isolated user group on connect.
/// Mirrors AuditHub architecture.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub<INotificationHubClient>
{
    private const string NotificationGroupItemKey = "Scripe.NotificationHub.GroupName";

    private readonly ILogger<NotificationHub> _logger;
    private readonly INotificationService _notificationService;
    private readonly ICurrentUser? _currentUser;

    public NotificationHub(
        ILogger<NotificationHub> logger,
        INotificationService notificationService,
        ICurrentUser? currentUser = null
    )
    {
        _logger = logger;
        _notificationService = notificationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// On connect: auto-join tenant-isolated user group and push current unread count.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        // Personal notification streams are only for authenticated operational User principals.
        if (
            Context.User?.Identity?.IsAuthenticated != true
            || !AccountPrincipalTypes.TryReadSessionPrincipal(
                Context.User,
                out var isOperationalUser
            )
            || !isOperationalUser
            // PATs carry the owner's family and admin claims but have independent scopes.
            || Context.User.HasClaim("auth_method", "pat")
            || Context.User.HasClaim("auth_method", "api_key")
        )
        {
            Context.Abort();
            return;
        }

        var userId = GetUserId();
        if (userId.HasValue)
        {
            var tenantId = GetTenantId();
            var groupName = HubGroupNames.ForNotificationUser(tenantId, userId.Value);
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            if (Context.Items is not null)
            {
                Context.Items[NotificationGroupItemKey] = groupName;
            }
            _logger.LogDebug(
                "NotificationHub: {ConnectionId} joined tenant-isolated group {GroupName}",
                Context.ConnectionId,
                groupName
            );

            // Push current tenant-scoped unread count immediately
            var count = await _notificationService.GetUnreadCountAsync(userId.Value, tenantId);
            await Clients.Caller.UnreadCountUpdated(count);
        }
        else
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// On disconnect: leave tenant-isolated user group.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Only remove groups recorded after a successful join.
        if (
            Context.Items is not null
            && Context.Items.TryGetValue(NotificationGroupItemKey, out var stored)
            && stored is string storedGroup
            && !string.IsNullOrWhiteSpace(storedGroup)
        )
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, storedGroup);
            _logger.LogDebug(
                "NotificationHub: {ConnectionId} left tenant-isolated group {GroupName}",
                Context.ConnectionId,
                storedGroup
            );
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Extract user ID from JWT claims or <see cref="ICurrentUser"/>.
    /// The JWT uses ClaimTypes.NameIdentifier (full URI), not short-form "sub" or "nameid".
    /// </summary>
    private Guid? GetUserId()
    {
        if (_currentUser is { IsAuthenticated: true, Id: Guid uid } && uid != Guid.Empty)
        {
            return uid;
        }

        var claim = Context
            .User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)
            ?.Value;
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }

    private Guid? GetTenantId()
    {
        if (_currentUser is { IsAuthenticated: true })
        {
            return _currentUser.EffectiveTenantId is { } tid && tid != Guid.Empty ? tid : null;
        }

        var claim = Context.User?.FindFirst("tenantId")?.Value;
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
