using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CrmContactOperationCorrelation"/> records.
/// </summary>
public class CrmContactOperationCorrelationRepository
    : Repository<CrmContactOperationCorrelation, Guid>,
        ICrmContactOperationCorrelationRepository
{
    private readonly CRMDbContext _crmContext;

    public CrmContactOperationCorrelationRepository(CRMDbContext context)
        : base(context)
    {
        _crmContext = context;
    }

    public async Task<IReadOnlyList<CrmContactOperationCorrelation>> GetByEntityAsync(
        string crmEntityType,
        Guid crmEntityId,
        CancellationToken ct = default
    )
    {
        return await _crmContext
            .ContactCorrelations.AsNoTracking()
            .Where(c => c.CrmEntityType == crmEntityType && c.CrmEntityId == crmEntityId)
            .OrderByDescending(c => c.CorrelatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
    }

    public async Task<bool> ExistsAsync(
        string crmEntityType,
        Guid crmEntityId,
        Guid canonicalContactId,
        string correlationKind,
        CancellationToken ct = default
    )
    {
        return await _crmContext
            .ContactCorrelations.AsNoTracking()
            .AnyAsync(
                c =>
                    c.CrmEntityType == crmEntityType
                    && c.CrmEntityId == crmEntityId
                    && c.CanonicalContactId == canonicalContactId
                    && c.CorrelationKind == correlationKind,
                ct
            );
    }
}
