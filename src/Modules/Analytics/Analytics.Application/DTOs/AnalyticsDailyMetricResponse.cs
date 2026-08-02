namespace Analytics.Application.DTOs;

/// <summary>
/// Read model for one daily operational-projection bucket.
/// </summary>
public sealed record AnalyticsDailyMetricResponse(
    string EventName,
    DateTime BucketDateUtc,
    long Count,
    decimal ValueSum,
    decimal? ValueMin,
    decimal? ValueMax,
    DateTime LastEventAt
);
