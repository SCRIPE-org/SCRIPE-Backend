namespace Core.Application.Documents;

/// <summary>
/// Canonical technology-independent report payload emitted by <see cref="IReportDatasetProvider"/>
/// and rendered by <see cref="IDocumentRenderEngine"/>.
/// </summary>
public sealed record ReportDocumentModel(
    string ReportKey,
    DocumentArtifactClass ArtifactClass,
    string Title,
    DateTime GeneratedAtUtc,
    string? Subtitle = null,
    string? CategoryBadge = null,
    string? ScopeBadgeLabel = null,
    string? GeneratedByDisplay = null,
    DateTime? PeriodFromUtc = null,
    DateTime? PeriodToUtc = null,
    string? TimeZoneId = null,
    IReadOnlyList<KeyValuePair<string, string>>? AppliedFilters = null,
    IReadOnlyList<ReportKpiCard>? KpiCards = null,
    IReadOnlyList<ReportChartModel>? Charts = null,
    IReadOnlyList<ReportTableSection>? Sections = null,
    IReadOnlyList<string>? Footnotes = null,
    DocumentOrientation Orientation = DocumentOrientation.Portrait
);
