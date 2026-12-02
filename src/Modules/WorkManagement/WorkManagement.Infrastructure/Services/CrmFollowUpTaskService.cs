using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Microsoft.EntityFrameworkCore;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;
using WorkManagement.Infrastructure.Persistence;

namespace WorkManagement.Infrastructure.Services;

/// <summary>
/// Real WorkManagement provider implementing ICrmFollowUpTaskService.
/// Creates and manages tenant-isolated WorkItem entities attached to CRM records (D5/B).
/// </summary>
public sealed class CrmFollowUpTaskService : ICrmFollowUpTaskService
{
    private readonly WorkManagementDbContext _context;
    private readonly ICurrentUser _currentUser;

    public CrmFollowUpTaskService(WorkManagementDbContext context, ICurrentUser currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> CreateFollowUpWorkItemAsync(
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
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("WORK_TENANT_REQUIRED", "Tenant context is required.");
        }

        var normalizedTitle = title.Trim();
        var existingWorkItem = await _context
            .WorkItems.AsNoTracking()
            .FirstOrDefaultAsync(
                w =>
                    w.TenantId == tenantId.Value
                    && !w.IsDeleted
                    && w.IsActive
                    && w.OwnerEntityTypeKey == crmEntityTypeKey
                    && w.OwnerEntityId == crmEntityId
                    && w.Title == normalizedTitle
                    && w.AssignedToId == assigneeUserId,
                ct
            );

        if (existingWorkItem != null)
        {
            return existingWorkItem.Id;
        }

        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            Title = normalizedTitle,
            Description = description,
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Normal,
            DueAt = dueAtUtc,
            OwnerEntityTypeKey = crmEntityTypeKey,
            OwnerEntityId = crmEntityId,
            AssignedToId = assigneeUserId,
            IsActive = true,
        };

        _context.WorkItems.Add(workItem);
        await _context.SaveChangesAsync(ct);

        return workItem.Id;
    }

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> GetWorkItemStatusesAsync(
        IReadOnlyCollection<Guid> workItemIds,
        CancellationToken ct = default
    )
    {
        if (workItemIds.Count == 0)
        {
            IReadOnlyDictionary<Guid, string> empty = new Dictionary<Guid, string>();
            return Result.Success(empty);
        }

        var tenantId = _currentUser.EffectiveTenantId;
        var query = _context
            .WorkItems.AsNoTracking()
            .Where(w => !w.IsDeleted && workItemIds.Contains(w.Id));

        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            query = query.Where(w => w.TenantId == tenantId.Value);
        }

        var items = await query
            .Select(w => new { w.Id, Status = w.Status.ToString() })
            .ToListAsync(ct);

        IReadOnlyDictionary<Guid, string> dict = items.ToDictionary(x => x.Id, x => x.Status);
        return Result.Success(dict);
    }
}
