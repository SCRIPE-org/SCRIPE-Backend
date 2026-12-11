namespace Core.Application.Documents;

/// <summary>
/// Technology-independent chart definition consumed by stateless chart renderers.
/// </summary>
public sealed record ReportChartModel(
    string Title,
    ReportChartKind Kind,
    IReadOnlyList<ReportChartPoint> Points,
    string? Subtitle = null,
    string? PrimarySeriesLabel = null,
    string? SecondarySeriesLabel = null,
    string? ValueFormat = null
);
