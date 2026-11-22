using Finance.Application.DTOs;

namespace Finance.Application.Abstractions;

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
}
