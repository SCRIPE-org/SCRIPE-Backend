using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CrmApprovalDecision"/> records.
/// </summary>
public sealed class CrmApprovalDecisionRepository : ICrmApprovalDecisionRepository
{
    private readonly CRMDbContext _context;

    public CrmApprovalDecisionRepository(CRMDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CrmApprovalDecision>> GetByOpportunityAsync(
        Guid tenantId,
        Guid opportunityId,
        CancellationToken ct = default
    )
    {
        return await _context
            .ApprovalDecisions.AsNoTracking()
            .Where(d => !d.IsDeleted && d.TenantId == tenantId && d.OpportunityId == opportunityId)
            .OrderByDescending(d => d.DecidedAtUtc)
            .ToListAsync(ct);
    }

    public async Task AddAsync(CrmApprovalDecision decision, CancellationToken ct = default)
    {
        await _context.ApprovalDecisions.AddAsync(decision, ct);
    }
}
