namespace Integrations.Application.DTOs;

public sealed record ApiKeyChartDataPoint(
    DateTime Period,           // For hourly: exact hour UTC; for daily: midnight UTC
    long TotalHits,
    long SuccessHits,
    long FailureHits,
    double AvgResponseTimeMs
);
