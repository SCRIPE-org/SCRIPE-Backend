
using Core.Application.Abstractions;
using Core.Application.Authorization;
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
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;

    public AuditHub(
        ILogger<AuditHub> logger,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService
    )
    {
        _logger = logger;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Join a tenant-specific group to receive events scoped to that tenant.
    /// </summary>
    [PermissionRequired("audit.view")]
    public async Task JoinTenantGroup(string tenantId)
    {
        var parsedTenantId = ParseTenantId(tenantId);
        await EnsureTenantAuditAccessAsync(parsedTenantId);

        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.ForTenant(parsedTenantId));
        LogClientJoinedTenant(_logger, Context.ConnectionId, parsedTenantId.ToString());
    }

    /// <summary>
    /// Leave a tenant-specific group.
    /// </summary>
    [PermissionRequired("audit.view")]
    public async Task LeaveTenantGroup(string tenantId)
    {
        var parsedTenantId = ParseTenantId(tenantId);
        await EnsureTenantAuditAccessAsync(parsedTenantId);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroupNames.ForTenant(parsedTenantId));
        LogClientLeftTenant(_logger, Context.ConnectionId, parsedTenantId.ToString());
    }

    /// <summary>
    /// Join the global group (super admin — receives all events).
    /// </summary>
    [PlatformAdminOnly]
    public async Task JoinGlobalGroup()
    {
        EnsureGlobalAuditAccess();
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.Global);
        LogClientJoinedGlobal(_logger, Context.ConnectionId);
    }

    /// <summary>
    /// Leave the global group.
    /// </summary>
    [PlatformAdminOnly]
    public async Task LeaveGlobalGroup()
    {
        EnsureGlobalAuditAccess();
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

    private async Task EnsureTenantAuditAccessAsync(Guid tenantId)
    {
        if (!_currentUser.HasPermission("audit.view"))
        {
            throw new HubException("You are not authorized to access audit events for this tenant.");
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.view",
            Context.ConnectionAborted
        );

        // A concrete server-resolved scope is authoritative (and can include authorized
        // descendants). When the scope is unbounded, still require Identity tenant access.
        var canAccessTenant = accessibleTenantIds is null
            ? _currentUser.CanAccessTenant(tenantId)
            : accessibleTenantIds.Contains(tenantId);
        if (canAccessTenant)
        {
            return;
        }

        throw new HubException("You are not authorized to access audit events for this tenant.");
    }

    private void EnsureGlobalAuditAccess()
    {
        if (!_currentUser.IsSystemProtectedAdmin || !_currentUser.HasPermissionForTenant("audit.view", null))
        {
            throw new HubException("You are not authorized to access global audit events.");
        }
    }

    private static Guid ParseTenantId(string tenantId)
    {
        if (Guid.TryParse(tenantId, out var parsedTenantId))
        {
            return parsedTenantId;
        }

        throw new HubException("A valid tenant ID is required.");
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
