using Core.Application.Abstractions;
using WorkManagement.Domain.Interfaces;

namespace WorkManagement.Application.Services;

/// <summary>
/// Tenant scoping is handled by the repository's underlying DbContext
/// (automatic EF query filter on WorkItem.TenantId, same as every other read
/// in this module) -- the explicit tenantId parameter is accepted for
/// interface consistency but the ambient filter already does the real
/// enforcement. Same pattern as PartyKernelEntityExistenceChecker.
/// </summary>
public sealed class WorkManagementEntityExistenceChecker(
    IWorkItemRepository workItems
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["workmanagement.work-item"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "workmanagement.work-item" => await workItems.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
