using System.Threading.Channels;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Hubs;

/// <summary>
/// Maintains current-process AuditHub group membership and asynchronously removes
/// subscriptions when Identity permission caches are invalidated.
/// </summary>
public sealed class AuditHubSubscriptionRegistry : BackgroundService, IAuditHubSubscriptionRegistry
{
    private sealed class ConnectionSubscriptions(Guid adminId)
    {
        public Guid AdminId { get; } = adminId;

        public Dictionary<string, SubscriptionState> Groups { get; } = new(StringComparer.Ordinal);
    }

    private sealed record SubscriptionState(
        AuditHubAuthorizationRevision Revision,
        DateTime? ExpiresAt,
        long Generation
    );

    private sealed record SubscriptionToRemove(
        Guid AdminId,
        string ConnectionId,
        string GroupName,
        AuditHubAuthorizationRevision Revision,
        long Generation,
        bool IsForcedRemoval = false
    );

    private sealed record PendingGroupRemoval(Guid AdminId, string ConnectionId, string GroupName);

    private readonly object _gate = new();

    // Serialize SignalR group changes with tracking updates so an old revoke cannot
    // finish after a fresh join and leave a live, untracked group membership.
    private readonly SemaphoreSlim _groupOperationGate = new(1, 1);
    private readonly Dictionary<Guid, long> _adminRevisions = new();
    private readonly Dictionary<string, ConnectionSubscriptions> _connections = new(
        StringComparer.Ordinal
    );
    private readonly HashSet<Guid> _pendingAdminRevocations = new();
    private readonly HashSet<PendingGroupRemoval> _pendingGroupRemovals = new();
    private readonly Channel<byte> _signal = Channel.CreateBounded<byte>(
        new BoundedChannelOptions(1)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropWrite,
        }
    );
    private readonly IHubContext<AuditHub, IAuditHubClient> _hubContext;
    private readonly ILogger<AuditHubSubscriptionRegistry> _logger;
    private long _globalRevision;
    private long _nextSubscriptionGeneration;
    private bool _pendingGlobalRevocation;

    public AuditHubSubscriptionRegistry(
        IHubContext<AuditHub, IAuditHubClient> hubContext,
        ILogger<AuditHubSubscriptionRegistry> logger
    )
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public AuditHubAuthorizationRevision CaptureAuthorizationRevision(Guid adminId)
    {
        lock (_gate)
        {
            return new AuditHubAuthorizationRevision(
                _globalRevision,
                _adminRevisions.GetValueOrDefault(adminId)
            );
        }
    }

    public async Task<bool> TryAddAuthorizedSubscriptionAsync(
        Guid adminId,
        string connectionId,
        string groupName,
        AuditHubAuthorizationRevision revision,
        DateTime? expiresAt = null,
        CancellationToken ct = default
    )
    {
        await _groupOperationGate.WaitAsync(ct);
        try
        {
            lock (_gate)
            {
                if (
                    _pendingGroupRemovals.Any(removal =>
                        removal.ConnectionId == connectionId && removal.GroupName == groupName
                    )
                )
                {
                    return false;
                }
            }

            try
            {
                await _hubContext.Groups.AddToGroupAsync(connectionId, groupName, ct);
            }
            catch
            {
                EnqueueForcedRemoval(adminId, connectionId, groupName);
                throw;
            }

            var registered = false;
            lock (_gate)
            {
                var currentRevision = new AuditHubAuthorizationRevision(
                    _globalRevision,
                    _adminRevisions.GetValueOrDefault(adminId)
                );
                if (
                    (!expiresAt.HasValue || expiresAt.Value > DateTime.UtcNow)
                    && revision == currentRevision
                )
                {
                    if (
                        !_connections.TryGetValue(connectionId, out var existing)
                        || existing.AdminId == adminId
                    )
                    {
                        if (existing is null)
                        {
                            existing = new ConnectionSubscriptions(adminId);
                            _connections.Add(connectionId, existing);
                        }

                        existing.Groups[groupName] = new SubscriptionState(
                            revision,
                            expiresAt,
                            ++_nextSubscriptionGeneration
                        );
                        registered = true;
                    }
                }
            }

            if (!registered)
            {
                try
                {
                    await _hubContext.Groups.RemoveFromGroupAsync(connectionId, groupName, ct);
                }
                catch
                {
                    EnqueueForcedRemoval(adminId, connectionId, groupName);
                    throw;
                }
            }

            return registered;
        }
        finally
        {
            _groupOperationGate.Release();
        }
    }

    public async Task RemoveSubscriptionAsync(
        string connectionId,
        string groupName,
        CancellationToken ct = default
    )
    {
        await _groupOperationGate.WaitAsync(ct);
        try
        {
            await _hubContext.Groups.RemoveFromGroupAsync(connectionId, groupName, ct);
            lock (_gate)
            {
                if (_connections.TryGetValue(connectionId, out var subscriptions))
                {
                    subscriptions.Groups.Remove(groupName);
                    RemoveEmptyConnection(connectionId, subscriptions);
                }
            }
        }
        finally
        {
            _groupOperationGate.Release();
        }
    }

    public async Task RemoveConnectionAsync(string connectionId)
    {
        await _groupOperationGate.WaitAsync();
        try
        {
            lock (_gate)
            {
                _connections.Remove(connectionId);
            }
        }
        finally
        {
            _groupOperationGate.Release();
        }
    }

    public void RequestAdminRevocation(Guid adminId)
    {
        lock (_gate)
        {
            _adminRevisions[adminId] = _adminRevisions.GetValueOrDefault(adminId) + 1;
            _pendingAdminRevocations.Add(adminId);
        }

        SignalWorker();
    }

    public void RequestAllRevocation()
    {
        lock (_gate)
        {
            _globalRevision++;
            _pendingGlobalRevocation = true;
        }

        SignalWorker();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    stoppingToken
                );
                var signalAvailable = _signal
                    .Reader.WaitToReadAsync(waitCancellation.Token)
                    .AsTask();
                var expiryCheck = Task.Delay(TimeSpan.FromSeconds(1), waitCancellation.Token);
                var completedWait = await Task.WhenAny(signalAvailable, expiryCheck);
                waitCancellation.Cancel();

                if (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                if (completedWait == signalAvailable && !await signalAvailable)
                {
                    break;
                }

                while (_signal.Reader.TryRead(out _)) { }

                var (revokeAll, adminIds) = TakePendingRevocations();
                var subscriptionsToRemove = SnapshotPendingGroupRemovals()
                    .Concat(SnapshotSubscriptions(revokeAll, adminIds))
                    .Concat(SnapshotExpiredSubscriptions(DateTime.UtcNow))
                    .DistinctBy(subscription => (subscription.ConnectionId, subscription.GroupName))
                    .ToArray();
                var failedAdminIds = new HashSet<Guid>();
                var allFailed = false;

                foreach (var subscription in subscriptionsToRemove)
                {
                    try
                    {
                        await RemoveStaleSubscriptionAsync(subscription, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogWarning(
                            exception,
                            "Failed to revoke AuditHub group {GroupName} from connection {ConnectionId}; retrying",
                            subscription.GroupName,
                            subscription.ConnectionId
                        );
                        allFailed |= revokeAll;
                        failedAdminIds.Add(subscription.AdminId);
                    }
                }

                if (allFailed || failedAdminIds.Count > 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    RequeueRevocations(allFailed, failedAdminIds);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal hosted-service shutdown.
        }
    }

    private void SignalWorker() => _signal.Writer.TryWrite(0);

    private void EnqueueForcedRemoval(Guid adminId, string connectionId, string groupName)
    {
        lock (_gate)
        {
            _pendingGroupRemovals.Add(new PendingGroupRemoval(adminId, connectionId, groupName));
        }

        SignalWorker();
    }

    private (bool RevokeAll, Guid[] AdminIds) TakePendingRevocations()
    {
        lock (_gate)
        {
            var revokeAll = _pendingGlobalRevocation;
            _pendingGlobalRevocation = false;
            var adminIds = _pendingAdminRevocations.ToArray();
            _pendingAdminRevocations.Clear();
            return (revokeAll, adminIds);
        }
    }

    private SubscriptionToRemove[] SnapshotSubscriptions(
        bool revokeAll,
        IReadOnlyCollection<Guid> adminIds
    )
    {
        var selectedAdmins = new HashSet<Guid>(adminIds);
        lock (_gate)
        {
            return _connections
                .SelectMany(connection =>
                    connection
                        .Value.Groups.Where(group =>
                            (revokeAll && group.Value.Revision.GlobalRevision < _globalRevision)
                            || (
                                selectedAdmins.Contains(connection.Value.AdminId)
                                && group.Value.Revision.AdminRevision
                                    < _adminRevisions.GetValueOrDefault(connection.Value.AdminId)
                            )
                        )
                        .Select(group => new SubscriptionToRemove(
                            connection.Value.AdminId,
                            connection.Key,
                            group.Key,
                            group.Value.Revision,
                            group.Value.Generation
                        ))
                )
                .ToArray();
        }
    }

    private SubscriptionToRemove[] SnapshotExpiredSubscriptions(DateTime utcNow)
    {
        lock (_gate)
        {
            return _connections
                .SelectMany(connection =>
                    connection
                        .Value.Groups.Where(group =>
                            group.Value.ExpiresAt.HasValue && group.Value.ExpiresAt.Value <= utcNow
                        )
                        .Select(group => new SubscriptionToRemove(
                            connection.Value.AdminId,
                            connection.Key,
                            group.Key,
                            group.Value.Revision,
                            group.Value.Generation
                        ))
                )
                .ToArray();
        }
    }

    private SubscriptionToRemove[] SnapshotPendingGroupRemovals()
    {
        lock (_gate)
        {
            return _pendingGroupRemovals
                .Select(removal => new SubscriptionToRemove(
                    removal.AdminId,
                    removal.ConnectionId,
                    removal.GroupName,
                    default,
                    0,
                    IsForcedRemoval: true
                ))
                .ToArray();
        }
    }

    private async Task RemoveStaleSubscriptionAsync(
        SubscriptionToRemove subscription,
        CancellationToken ct
    )
    {
        await _groupOperationGate.WaitAsync(ct);
        try
        {
            lock (_gate)
            {
                if (
                    !_connections.TryGetValue(subscription.ConnectionId, out var current)
                    || current.AdminId != subscription.AdminId
                    || !current.Groups.TryGetValue(subscription.GroupName, out var state)
                )
                {
                    if (!subscription.IsForcedRemoval)
                    {
                        return;
                    }
                }
                else
                {
                    var currentRevision = new AuditHubAuthorizationRevision(
                        _globalRevision,
                        _adminRevisions.GetValueOrDefault(subscription.AdminId)
                    );
                    var stillAuthorized =
                        state.Revision == currentRevision
                        && (!state.ExpiresAt.HasValue || state.ExpiresAt.Value > DateTime.UtcNow);
                    if (
                        !subscription.IsForcedRemoval
                        && state.Generation != subscription.Generation
                        && stillAuthorized
                    )
                    {
                        return;
                    }
                }
            }

            await _hubContext.Groups.RemoveFromGroupAsync(
                subscription.ConnectionId,
                subscription.GroupName,
                ct
            );

            lock (_gate)
            {
                if (subscription.IsForcedRemoval)
                {
                    _pendingGroupRemovals.Remove(
                        new PendingGroupRemoval(
                            subscription.AdminId,
                            subscription.ConnectionId,
                            subscription.GroupName
                        )
                    );
                    if (
                        _connections.TryGetValue(subscription.ConnectionId, out var forcedCurrent)
                        && forcedCurrent.Groups.Remove(subscription.GroupName)
                    )
                    {
                        RemoveEmptyConnection(subscription.ConnectionId, forcedCurrent);
                    }
                }

                if (
                    _connections.TryGetValue(subscription.ConnectionId, out var current)
                    && current.AdminId == subscription.AdminId
                    && current.Groups.TryGetValue(subscription.GroupName, out var state)
                )
                {
                    var currentRevision = new AuditHubAuthorizationRevision(
                        _globalRevision,
                        _adminRevisions.GetValueOrDefault(subscription.AdminId)
                    );
                    if (
                        state.Revision != currentRevision
                        || (state.ExpiresAt.HasValue && state.ExpiresAt.Value <= DateTime.UtcNow)
                    )
                    {
                        current.Groups.Remove(subscription.GroupName);
                        RemoveEmptyConnection(subscription.ConnectionId, current);
                    }
                }
            }
        }
        finally
        {
            _groupOperationGate.Release();
        }
    }

    private void RemoveEmptyConnection(string connectionId, ConnectionSubscriptions subscriptions)
    {
        if (subscriptions.Groups.Count == 0)
        {
            _connections.Remove(connectionId);
        }
    }

    private void RequeueRevocations(bool allFailed, IEnumerable<Guid> failedAdminIds)
    {
        lock (_gate)
        {
            if (allFailed)
            {
                _pendingGlobalRevocation = true;
            }

            if (failedAdminIds.Any())
            {
                foreach (var adminId in failedAdminIds)
                {
                    _adminRevisions[adminId] = _adminRevisions.GetValueOrDefault(adminId) + 1;
                }

                _pendingAdminRevocations.UnionWith(failedAdminIds);
            }
        }

        SignalWorker();
    }
}
