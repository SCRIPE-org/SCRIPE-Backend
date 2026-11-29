using System.Collections.Concurrent;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Safe in-memory fallback implementation of ICrmFollowUpTaskService when WorkManagement is not registered.
/// </summary>
public sealed class FallbackCrmFollowUpTaskService : ICrmFollowUpTaskService
{
    private static readonly ConcurrentDictionary<Guid, string> StatusCache = new();

    public Task<Result<Guid>> CreateFollowUpWorkItemAsync(
        string crmEntityTypeKey,
        Guid crmEntityId,
        string title,
        string? description,
        Guid assigneeUserId,
        DateTime? dueAtUtc,
        string idempotencyKeyHash,
        string payloadHash,
        CancellationToken ct = default
    )
    {
        var workItemId = Guid.NewGuid();
        StatusCache[workItemId] = "Todo";
        return Task.FromResult(Result<Guid>.Success(workItemId));
    }

    public Task<Result<IReadOnlyDictionary<Guid, string>>> GetWorkItemStatusesAsync(
        IReadOnlyCollection<Guid> workItemIds,
        CancellationToken ct = default
    )
    {
        var result = new Dictionary<Guid, string>();
        foreach (var id in workItemIds)
        {
            result[id] = StatusCache.TryGetValue(id, out var status) ? status : "Todo";
        }

        IReadOnlyDictionary<Guid, string> readOnly = result;
        return Task.FromResult(Result.Success(readOnly));
    }
}
