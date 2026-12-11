namespace Core.Application.Documents;

/// <summary>
/// Single data point within a <see cref="ReportChartModel"/>.
/// </summary>
public sealed record ReportChartPoint(
    string Label,
    double Value,
    double? SecondaryValue = null,
    string? ColorHex = null
);
