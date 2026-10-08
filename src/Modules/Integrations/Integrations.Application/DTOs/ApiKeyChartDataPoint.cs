namespace Integrations.Application.DTOs;

/// <summary>
/// Represents the ApiKeyChartDataPoint type.
/// </summary>
public sealed record ApiKeyChartDataPoint(
    DateTime Period,           // For hourly: exact hour UTC; for daily: midnight UTC
    long TotalHits,
    long SuccessHits,
    long FailureHits,
    double AvgResponseTimeMs
);
