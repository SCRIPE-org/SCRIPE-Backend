using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Hubs;

/// <summary>
/// Strongly-typed client interface for BulkProgressHub.
/// </summary>
public interface IBulkProgressHubClient
{
    /// <summary>Push a progress update for a bulk operation.</summary>
    Task ProgressUpdated(BulkProgressUpdate update);

    /// <summary>Notify that a bulk operation has completed.</summary>
    Task OperationCompleted(BulkCompletionUpdate update);

    /// <summary>Notify that a bulk operation has failed.</summary>
    Task OperationFailed(BulkFailureUpdate update);
}

/// <summary>Progress update DTO pushed via SignalR.</summary>
public record BulkProgressUpdate(
    Guid OperationId,
    int TotalRows,
    int ProcessedRows,
    int FailedRows,
    int SkippedRows,
    double ProgressPercent,
    string EntityType,
    string Status);

/// <summary>Completion update DTO pushed via SignalR.</summary>
public record BulkCompletionUpdate(
    Guid OperationId,
    int TotalRows,
    int ProcessedRows,
    int FailedRows,
    int SkippedRows,
    string? ResultFileUrl,
    string? ErrorLogUrl,
    DateTime CompletedAt);

/// <summary>Failure update DTO pushed via SignalR.</summary>
public record BulkFailureUpdate(
    Guid OperationId,
    string ErrorMessage,
    DateTime FailedAt);

/// <summary>
/// SignalR hub for real-time bulk operation progress broadcasting.
/// Clients join an operation-specific group to receive targeted updates.
/// </summary>
[Authorize]
public sealed class BulkProgressHub : Hub<IBulkProgressHubClient>
{
    private readonly ILogger<BulkProgressHub> _logger;

    public BulkProgressHub(ILogger<BulkProgressHub> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Subscribe to progress updates for a specific bulk operation.
    /// </summary>
    public async Task SubscribeToOperation(Guid operationId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"bulk_{operationId}");
        _logger.LogDebug(
            "BulkProgressHub: {ConnectionId} subscribed to operation {OperationId}",
            Context.ConnectionId, operationId);
    }

    /// <summary>
    /// Unsubscribe from a specific bulk operation.
    /// </summary>
    public async Task UnsubscribeFromOperation(Guid operationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"bulk_{operationId}");
        _logger.LogDebug(
            "BulkProgressHub: {ConnectionId} unsubscribed from operation {OperationId}",
            Context.ConnectionId, operationId);
    }

    /// <summary>
    /// Subscribe to all operations for a tenant.
    /// </summary>
    public async Task SubscribeToTenant(Guid tenantId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"bulk_tenant_{tenantId}");
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogDebug(
            "BulkProgressHub client connected: {ConnectionId}",
            Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogDebug(
            "BulkProgressHub client disconnected: {ConnectionId}, Reason: {Reason}",
            Context.ConnectionId, exception?.Message);
        await base.OnDisconnectedAsync(exception);
    }
}
