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
public sealed class AuditHub : Hub<IAuditHubClient>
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
        _logger.LogDebug(
            "Client {ConnectionId} joined tenant group {TenantId}",
            Context.ConnectionId,
            tenantId
        );
    }

    /// <summary>
    /// Leave a tenant-specific group.
    /// </summary>
    public async Task LeaveTenantGroup(string tenantId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroupNames.ForTenant(tenantId));
        _logger.LogDebug(
            "Client {ConnectionId} left tenant group {TenantId}",
            Context.ConnectionId,
            tenantId
        );
    }

    /// <summary>
    /// Join the global group (super admin — receives all events).
    /// </summary>
    public async Task JoinGlobalGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.Global);
        _logger.LogDebug("Client {ConnectionId} joined global group", Context.ConnectionId);
    }

    /// <summary>
    /// Leave the global group.
    /// </summary>
    public async Task LeaveGlobalGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroupNames.Global);
        _logger.LogDebug("Client {ConnectionId} left global group", Context.ConnectionId);
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation(
            "SignalR client connected: {ConnectionId}, User: {User}",
            Context.ConnectionId,
            Context.User?.Identity?.Name ?? "unknown"
        );
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation(
            "SignalR client disconnected: {ConnectionId}, Reason: {Reason}",
            Context.ConnectionId,
            exception?.Message ?? "clean"
        );
        await base.OnDisconnectedAsync(exception);
    }
}
