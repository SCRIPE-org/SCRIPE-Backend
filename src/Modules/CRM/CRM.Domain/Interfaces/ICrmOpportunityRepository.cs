using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository interface for CRM Opportunity aggregate roots.
/// </summary>
public interface ICrmOpportunityRepository : IRepository<CrmOpportunity, Guid>
{
    Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        string? search = null,
        OpportunityStatus? status = null,
        string? stageKey = null,
        string? currencyCode = null,
        CancellationToken ct = default);

    Task<CrmOpportunity?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<CrmOpportunityStageHistory>> GetStageHistoryAsync(Guid opportunityId, CancellationToken ct = default);

    void AddStageHistory(CrmOpportunityStageHistory history);

    Task<IReadOnlyList<CrmOpportunity>> GetOpenWithoutPartyAsync(CancellationToken ct = default);
}
