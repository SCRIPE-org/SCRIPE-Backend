namespace Core.Application.Abstractions;

/// <summary>
/// Usage metering service for tracking feature consumption.
/// Supports both tenant-level (Tier 1) and user-level (Tier 2) metering.
///
/// Real-time counters stored in Redis, flushed to persistent storage every 5 minutes.
/// Period boundaries auto-align to billing cycle (monthly/yearly).
///
/// Usage:
/// <code>
/// // Record a single usage event (tenant-level):
/// await _metering.RecordUsageAsync(tenantId, null, "api_calls");
///
/// // Record user-level usage:
/// await _metering.RecordUsageAsync(tenantId, userId, "erp.invoices_created");
///
/// // Record bulk usage:
/// await _metering.RecordUsageAsync(tenantId, null, "storage_bytes", quantity: fileSize);
/// </code>
/// </summary>
public interface IMeteringService
{
    /// <summary>
    /// Records a usage event. Atomic increment in Redis.
    /// </summary>
    /// <param name="tenantId">Tenant context</param>
    /// <param name="userId">Optional user context (null = tenant-level metering)</param>
    /// <param name="featureKey">Feature being consumed (e.g., "erp.max_invoices_per_month")</param>
    /// <param name="quantity">Amount to increment (default 1)</param>
    /// <param name="ct">Cancellation token</param>
    Task RecordUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        long quantity = 1,
        CancellationToken ct = default);

    /// <summary>
    /// Gets current usage for the active billing period.
    /// </summary>
    Task<long> GetCurrentUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        CancellationToken ct = default);

    /// <summary>
    /// Gets usage summary for a specific date range.
    /// </summary>
    Task<MeteringPeriodUsage> GetPeriodUsageAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken ct = default);

    /// <summary>
    /// Resets usage counter for a specific feature (used on billing cycle rollover).
    /// </summary>
    Task ResetPeriodAsync(
        Guid tenantId,
        Guid? userId,
        string featureKey,
        CancellationToken ct = default);

    /// <summary>
    /// Gets a summary of all tracked features' usage for a tenant/user.
    /// </summary>
    Task<IReadOnlyList<FeatureUsageSummary>> GetUsageSummaryAsync(
        Guid tenantId,
        Guid? userId,
        CancellationToken ct = default);
}

/// <summary>Usage data for a specific period.</summary>
public record MeteringPeriodUsage(
    string FeatureKey,
    long TotalQuantity,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    int DataPointCount);

/// <summary>Summary of a single feature's usage vs its limit.</summary>
public record FeatureUsageSummary(
    string FeatureKey,
    long CurrentUsage,
    long Limit,
    double PercentUsed,
    string Unit);
