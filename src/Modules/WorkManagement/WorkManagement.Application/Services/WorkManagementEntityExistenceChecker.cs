using Core.Application.Abstractions;
using WorkManagement.Application.Queries;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Services;

/// <summary>
/// Fail-closed existence, tenant boundary, own-scope, and <see cref="IEntityReadAuthorizer"/>
/// owner authorization checker for <c>workmanagement.work-item</c>.
/// </summary>
public sealed class WorkManagementEntityExistenceChecker(
    IWorkItemRepository workItems,
    ICurrentUser? currentUser = null,
    IServiceProvider? serviceProvider = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["workmanagement.work-item"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            currentUser is null
            || !string.Equals(
                entityTypeKey?.Trim(),
                "workmanagement.work-item",
                StringComparison.OrdinalIgnoreCase
            )
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        var item = await workItems.GetByIdAsync(entityId, ct);
        if (item is null || item.IsDeleted || !IsAuthorizedTenant(item, tenantId))
            return false;

        if (!WorkItemAccessGuard.CanAccessOwnScope(currentUser, "work-items.view", item))
            return false;

        var authorizer =
            serviceProvider?.GetService(typeof(IEntityReadAuthorizer)) as IEntityReadAuthorizer;
        return await WorkItemAccessGuard.CanAccessOwnerAsync(authorizer, item, ct);
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            currentUser is null
            || entityIds.Count == 0
            || !string.Equals(
                entityTypeKey?.Trim(),
                "workmanagement.work-item",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return new HashSet<Guid>();
        }

        var rows = await workItems.FindAsync(e => entityIds.Contains(e.Id) && !e.IsDeleted, ct);
        var authorizer =
            serviceProvider?.GetService(typeof(IEntityReadAuthorizer)) as IEntityReadAuthorizer;
        var allowed = new HashSet<Guid>();
        foreach (var item in rows)
        {
            if (
                IsAuthorizedTenant(item, tenantId)
                && WorkItemAccessGuard.CanAccessOwnScope(currentUser, "work-items.view", item)
                && await WorkItemAccessGuard.CanAccessOwnerAsync(authorizer, item, ct)
            )
            {
                allowed.Add(item.Id);
            }
        }

        return allowed;
    }

    private bool IsAuthorizedTenant(WorkItem entity, Guid? requestedTenantId)
    {
        if (requestedTenantId is { } req && req != Guid.Empty)
        {
            return entity.TenantId == req && currentUser!.CanAccessTenant(req);
        }

        return WorkItemAccessGuard.CanAccessTenant(currentUser!, entity);
    }
}
