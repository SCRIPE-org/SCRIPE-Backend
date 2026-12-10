using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository for server-authoritative CRM Approval Decisions (<see cref="CrmApprovalDecision"/>).
/// </summary>
public interface ICrmApprovalDecisionRepository
{
    Task<IReadOnlyList<CrmApprovalDecision>> GetByOpportunityAsync(
        Guid tenantId,
        Guid opportunityId,
        CancellationToken ct = default
    );

    Task AddAsync(CrmApprovalDecision decision, CancellationToken ct = default);
}
