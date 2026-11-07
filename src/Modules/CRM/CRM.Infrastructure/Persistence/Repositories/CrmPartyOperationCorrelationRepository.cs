using CRM.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CrmPartyOperationCorrelation"/> records.
/// </summary>
public class CrmPartyOperationCorrelationRepository
    : Repository<CrmPartyOperationCorrelation, Guid>,
        ICrmPartyOperationCorrelationRepository
{
    private readonly CRMDbContext _crmContext;

    public CrmPartyOperationCorrelationRepository(CRMDbContext context)
        : base(context)
    {
        _crmContext = context;
    }

    public async Task<IReadOnlyList<CrmPartyOperationCorrelation>> GetByEntityAsync(
        string crmEntityType,
        Guid crmEntityId,
        CancellationToken ct = default
    )
    {
        return await _crmContext
            .PartyCorrelations.AsNoTracking()
            .Where(c => c.CrmEntityType == crmEntityType && c.CrmEntityId == crmEntityId)
            .OrderByDescending(c => c.CorrelatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
    }

    public async Task<bool> ExistsAsync(
        string crmEntityType,
        Guid crmEntityId,
        Guid partyId,
        string correlationKind,
        CancellationToken ct = default
    )
    {
        return await _crmContext
            .PartyCorrelations.AsNoTracking()
            .AnyAsync(
                c =>
                    c.CrmEntityType == crmEntityType
                    && c.CrmEntityId == crmEntityId
                    && c.PartyId == partyId
                    && c.CorrelationKind == correlationKind,
                ct
            );
    }
}
