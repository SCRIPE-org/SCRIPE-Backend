
using Core.Application.Abstractions;
using Core.Application.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Hubs;

/// <summary>
/// SignalR hub for real-time audit event broadcasting.
/// Uses strongly-typed client interface for compile-time safety.
/// Clients join tenant-specific groups to receive scoped events.
/// </summary>
[Authorize]
public sealed partial class AuditHub : Hub<IAuditHubClient>
{
    private readonly ILogger<AuditHub> _logger;

    public AuditHub(ILogger<AuditHub> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Join a tenant-specific group to receive events scoped to that tenant.
    /// </summary>
    public async Task JoinTenantGroup(string tenantId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.ForTenant(tenantId));
        LogClientJoinedTenant(_logger, Context.ConnectionId, tenantId);
    }

    /// <summary>
    /// Leave a tenant-specific group.
    /// </summary>
    public async Task LeaveTenantGroup(string tenantId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroupNames.ForTenant(tenantId));
        LogClientLeftTenant(_logger, Context.ConnectionId, tenantId);
    }

    /// <summary>
    /// Join the global group (super admin — receives all events).
    /// </summary>
    public async Task JoinGlobalGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.Global);
        LogClientJoinedGlobal(_logger, Context.ConnectionId);
    }

    /// <summary>
    /// Leave the global group.
    /// </summary>
    public async Task LeaveGlobalGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroupNames.Global);
        LogClientLeftGlobal(_logger, Context.ConnectionId);
    }

    public override async Task OnConnectedAsync()
    {
        LogClientConnected(_logger, Context.ConnectionId, Context.User?.Identity?.Name ?? "unknown");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        LogClientDisconnected(_logger, Context.ConnectionId, exception?.Message ?? "clean");
        await base.OnDisconnectedAsync(exception);
    }

    #region LoggerMessages

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} joined tenant group {TenantId}")]
    private static partial void LogClientJoinedTenant(ILogger logger, string connectionId, string tenantId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} left tenant group {TenantId}")]
    private static partial void LogClientLeftTenant(ILogger logger, string connectionId, string tenantId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} joined global group")]
    private static partial void LogClientJoinedGlobal(ILogger logger, string connectionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} left global group")]
    private static partial void LogClientLeftGlobal(ILogger logger, string connectionId);

    [LoggerMessage(Level = LogLevel.Information, Message = "SignalR client connected: {ConnectionId}, User: {User}")]
    private static partial void LogClientConnected(ILogger logger, string connectionId, string user);

    [LoggerMessage(Level = LogLevel.Information, Message = "SignalR client disconnected: {ConnectionId}, Reason: {Reason}")]
    private static partial void LogClientDisconnected(ILogger logger, string connectionId, string reason);

    #endregion
}
