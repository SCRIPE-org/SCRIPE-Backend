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
    private readonly IAuditHubSubscriptionRegistry _subscriptions;
    private readonly IScopeGrantResolver? _scopeGrantResolver;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    public AuditHub(
        ILogger<AuditHub> logger,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IAuditHubSubscriptionRegistry subscriptions,
        IScopeGrantResolver? scopeGrantResolver = null,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _logger = logger;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _subscriptions = subscriptions;
        _scopeGrantResolver = scopeGrantResolver;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Join a tenant-specific group to receive events scoped to that tenant.
    /// </summary>
    [PermissionRequired("audit.view")]
    public async Task JoinTenantGroup(string tenantId)
    {
        var parsedTenantId = ParseTenantId(tenantId);
        var adminId = RequireAdminId();
        var revision = _subscriptions.CaptureAuthorizationRevision(adminId);
        var activeGrant = _scopeGrantResolver is null
            ? null
            : await _scopeGrantResolver.GetActiveGrantAsync(
                adminId,
                "audit.view",
                Context.ConnectionAborted
            );
        await EnsureTenantAuditAccessAsync(parsedTenantId);

        var groupName = HubGroupNames.ForTenant(parsedTenantId);
        if (
            !await _subscriptions.TryAddAuthorizedSubscriptionAsync(
                adminId,
                Context.ConnectionId,
                groupName,
                revision,
                activeGrant?.ExpiresAt,
                Context.ConnectionAborted
            )
        )
        {
            throw new HubException("Your audit access changed. Reconnect and try again.");
        }

        LogClientJoinedTenant(_logger, Context.ConnectionId, parsedTenantId.ToString());
    }

    /// <summary>
    /// Leave a tenant-specific group.
    /// </summary>
    [PermissionRequired("audit.view")]
    public async Task LeaveTenantGroup(string tenantId)
    {
        var parsedTenantId = ParseTenantId(tenantId);
        RequireAdminId();
        await EnsureTenantAuditAccessAsync(parsedTenantId);

        var groupName = HubGroupNames.ForTenant(parsedTenantId);
        await _subscriptions.RemoveSubscriptionAsync(
            Context.ConnectionId,
            groupName,
            Context.ConnectionAborted
        );
        LogClientLeftTenant(_logger, Context.ConnectionId, parsedTenantId.ToString());
    }

    /// <summary>
    /// Join the global group (super admin — receives all events).
    /// </summary>
    [PlatformAdminOnly]
    public async Task JoinGlobalGroup()
    {
        var adminId = RequireAdminId();
        var revision = _subscriptions.CaptureAuthorizationRevision(adminId);
        EnsureGlobalAuditAccess();
        if (
            !await _subscriptions.TryAddAuthorizedSubscriptionAsync(
                adminId,
                Context.ConnectionId,
                HubGroupNames.Global,
                revision,
                ct: Context.ConnectionAborted
            )
        )
        {
            throw new HubException("Your audit access changed. Reconnect and try again.");
        }

        LogClientJoinedGlobal(_logger, Context.ConnectionId);
    }

    /// <summary>
    /// Leave the global group.
    /// </summary>
    [PlatformAdminOnly]
    public async Task LeaveGlobalGroup()
    {
        RequireAdminId();
        EnsureGlobalAuditAccess();
        await _subscriptions.RemoveSubscriptionAsync(
            Context.ConnectionId,
            HubGroupNames.Global,
            Context.ConnectionAborted
        );
        LogClientLeftGlobal(_logger, Context.ConnectionId);
    }

    public override async Task OnConnectedAsync()
    {
        LogClientConnected(
            _logger,
            Context.ConnectionId,
            Context.User?.Identity?.Name ?? "unknown"
        );
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _subscriptions.RemoveConnectionAsync(Context.ConnectionId);
        LogClientDisconnected(_logger, Context.ConnectionId, exception?.Message ?? "clean");
        await base.OnDisconnectedAsync(exception);
    }

    private Guid RequireAdminId()
    {
        if (!_currentUser.IsAdmin || _currentUser.Id is not Guid adminId || adminId == Guid.Empty)
        {
            throw new HubException("Only authenticated administrators can access audit events.");
        }

        return adminId;
    }

    private async Task EnsureTenantAuditAccessAsync(Guid tenantId)
    {
        if (
            _featureChecker is not null
            && _permissionCatalog is not null
            && !await _permissionCatalog.IsPermissionFeatureEnabledAsync(
                "audit.view",
                _featureChecker,
                tenantId,
                Context.ConnectionAborted
            )
        )
        {
            throw new HubException("Audit is not enabled for this tenant.");
        }

        if (!_currentUser.HasPermission("audit.view"))
        {
            throw new HubException(
                "You are not authorized to access audit events for this tenant."
            );
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.view",
            Context.ConnectionAborted
        );
        // Permission scope and the established tenant-access policy are separate
        // gates. A null list represents an unrestricted permission scope, but it
        // does not grant tenant access by itself.
        var hasPermissionScope =
            accessibleTenantIds is null || accessibleTenantIds.Contains(tenantId);
        var hasTenantAccess = _currentUser.CanAccessTenant(tenantId);
        if (hasPermissionScope && hasTenantAccess)
        {
            return;
        }

        throw new HubException("You are not authorized to access audit events for this tenant.");
    }

    private void EnsureGlobalAuditAccess()
    {
        if (
            !_currentUser.IsSystemProtectedAdmin
            || !_currentUser.HasPermissionForTenant("audit.view", null)
        )
        {
            throw new HubException("You are not authorized to access global audit events.");
        }
    }

    private Guid ParseTenantId(string tenantId) => ParseTenantIdCore(tenantId);

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Client {ConnectionId} joined tenant group {TenantId}"
    )]
    private static partial void LogClientJoinedTenant(
        ILogger logger,
        string connectionId,
        string tenantId
    );

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Client {ConnectionId} left tenant group {TenantId}"
    )]
    private static partial void LogClientLeftTenant(
        ILogger logger,
        string connectionId,
        string tenantId
    );

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} joined global group")]
    private static partial void LogClientJoinedGlobal(ILogger logger, string connectionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client {ConnectionId} left global group")]
    private static partial void LogClientLeftGlobal(ILogger logger, string connectionId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "SignalR client connected: {ConnectionId}, User: {User}"
    )]
    private static partial void LogClientConnected(
        ILogger logger,
        string connectionId,
        string user
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "SignalR client disconnected: {ConnectionId}, Reason: {Reason}"
    )]
    private static partial void LogClientDisconnected(
        ILogger logger,
        string connectionId,
        string reason
    );

    #endregion
}
