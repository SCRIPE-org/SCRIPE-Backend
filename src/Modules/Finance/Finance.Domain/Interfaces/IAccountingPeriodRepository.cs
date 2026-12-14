using Core.Domain.Abstractions;
using Finance.Domain.Accounting;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>Repository contract for tenant and legal-entity scoped accounting periods.</summary>
public interface IAccountingPeriodRepository : IRepository<AccountingPeriod, Guid>
{
    /// <summary>Returns a paged list of accounting periods scoped to tenant and legal entity.</summary>
    Task<(IReadOnlyList<AccountingPeriod> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        Guid legalEntityId,
        int page,
        int pageSize,
        string? search,
        int? fiscalYear,
        AccountingPeriodStatus? status,
        CancellationToken ct = default
    );

    /// <summary>Checks whether another period in the same legal entity already uses the code.</summary>
    Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        Guid legalEntityId,
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether another period in the same legal entity already uses the fiscal year and period number.</summary>
    Task<bool> ExistsByFiscalYearAndNumberAsync(
        Guid tenantId,
        Guid legalEntityId,
        int fiscalYear,
        int periodNumber,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether the date range overlaps any existing non-deleted period for the legal entity.</summary>
    Task<bool> HasOverlappingDatesAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>Returns periods matching the provided IDs within the tenant.</summary>
    Task<IReadOnlyList<AccountingPeriod>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>Finds an active open period for the legal entity whose date range covers the target date.</summary>
    Task<AccountingPeriod?> GetOpenForDateAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateOnly date,
        CancellationToken ct = default
    );
}
