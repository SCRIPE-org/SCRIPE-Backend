using Finance.Application.DTOs;
using Finance.Domain.Interfaces;

namespace Finance.Application.Abstractions;

/// <summary>
/// Read-only analytical aggregation queries for Finance operational reporting.
/// </summary>
public interface IFinanceAnalyticsRepository
{
    Task<IReadOnlyList<VenueMoneySummaryItem>> GetSummaryAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<VenueMoneyTrendBucket>> GetTrendAsync(
        Guid tenantId,
        DateTime dateFromUtc,
        DateTime dateToUtc,
        string interval,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<VenueMoneyResourcePerformance>> GetByResourceAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<VenueMoneyTimeOfDayBucket>> GetByTimeOfDayAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<VenueMoneyPaymentMethodItem>> GetPaymentMethodsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<VenueMoneySummaryItem>> GetScopedSummaryAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<VenueMoneySummaryItem>>([]);

    Task<IReadOnlyList<VenueMoneyTrendBucket>> GetScopedTrendAsync(
        Guid tenantId,
        DateTime dateFromUtc,
        DateTime dateToUtc,
        string interval,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<VenueMoneyTrendBucket>>([]);

    Task<IReadOnlyList<VenueMoneyResourcePerformance>> GetScopedByResourceAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<VenueMoneyResourcePerformance>>([]);

    Task<IReadOnlyList<VenueMoneyTimeOfDayBucket>> GetScopedByTimeOfDayAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<VenueMoneyTimeOfDayBucket>>([]);

    Task<IReadOnlyList<VenueMoneyPaymentMethodItem>> GetScopedPaymentMethodsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<VenueMoneyPaymentMethodItem>>([]);
}
