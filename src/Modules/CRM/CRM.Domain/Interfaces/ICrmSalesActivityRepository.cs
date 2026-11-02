using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for append-only CRM Sales Activities.
/// </summary>
public interface ICrmSalesActivityRepository : IRepository<CrmSalesActivity, Guid>
{
    Task<(IReadOnlyList<CrmSalesActivity> Items, int TotalCount)> GetPagedActivitiesAsync(
        int page,
        int pageSize,
        Guid? leadId = null,
        Guid? accountId = null,
        Guid? opportunityId = null,
        SalesActivityKind? activityKind = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<CrmSalesActivity>> GetActivitiesByParentAsync(
        Guid? leadId,
        Guid? accountId,
        Guid? opportunityId,
        CancellationToken ct = default);
}
