using Core.Application.Common;

namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module contract for managing WorkManagement follow-up tasks linked to CRM entities (D5/B).
/// CRM stores durable task references (WorkItemRefId); WorkManagement owns task lifecycle state.
/// </summary>
public interface ICrmFollowUpTaskService
{
    Task<Result<Guid>> CreateFollowUpWorkItemAsync(
        string crmEntityTypeKey,
        Guid crmEntityId,
        string title,
        string? description,
        Guid assigneeUserId,
        DateTime? dueAtUtc,
        string idempotencyKeyHash,
        string payloadHash,
        CancellationToken ct = default
    );

    Task<Result<IReadOnlyDictionary<Guid, string>>> GetWorkItemStatusesAsync(
        IReadOnlyCollection<Guid> workItemIds,
        CancellationToken ct = default
    );
}
