using Core.Infrastructure.Persistence;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for tenant and legal-entity scoped accounting periods.</summary>
public class AccountingPeriodRepository
    : Repository<AccountingPeriod, Guid>,
        IAccountingPeriodRepository
{
    public AccountingPeriodRepository(FinanceDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<AccountingPeriod> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        int? fiscalYear,
        AccountingPeriodStatus? status,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.LegalEntityId == legalEntityId && !e.IsDeleted);

        if (fiscalYear.HasValue)
        {
            query = query.Where(e => e.FiscalYear == fiscalYear.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(e => e.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.Code.ToLower().Contains(term)
                || e.NameEn.ToLower().Contains(term)
                || e.NameAr.ToLower().Contains(term)
            );
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.FiscalYear)
            .ThenByDescending(e => e.PeriodNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        Guid legalEntityId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && e.Code.ToLower() == code.ToLower()
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    public Task<bool> ExistsByFiscalYearAndNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        int fiscalYear,
        int periodNumber,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && e.FiscalYear == fiscalYear
                    && e.PeriodNumber == periodNumber
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );

    public Task<bool> HasOverlappingDatesAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeId = null,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .AnyAsync(
                e =>
                    e.TenantId == tenantId
                    && e.LegalEntityId == legalEntityId
                    && !e.IsDeleted
                    && (!excludeId.HasValue || e.Id != excludeId.Value)
                    && e.StartDate <= endDate
                    && e.EndDate >= startDate,
                ct
            );

    public async Task<IReadOnlyList<AccountingPeriod>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) =>
        ids.Count == 0
            ? Array.Empty<AccountingPeriod>()
            : await AsNoTracking()
                .Where(e => e.TenantId == tenantId && ids.Contains(e.Id) && !e.IsDeleted)
                .ToListAsync(ct);

    public Task<AccountingPeriod?> GetOpenForDateAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly date,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && e.LegalEntityId == legalEntityId
                && !e.IsDeleted
                && e.Status == AccountingPeriodStatus.Open
                && e.StartDate <= date
                && e.EndDate >= date
            )
            .OrderByDescending(e => e.FiscalYear)
            .ThenByDescending(e => e.PeriodNumber)
            .FirstOrDefaultAsync(ct);
}
