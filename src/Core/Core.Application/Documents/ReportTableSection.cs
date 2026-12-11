namespace Core.Application.Documents;

/// <summary>
/// Tabular data section inside a <see cref="ReportDocumentModel"/>.
/// </summary>
public sealed record ReportTableSection(
    string Title,
    IReadOnlyList<ReportColumnSpec> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows,
    string? Subtitle = null,
    string? EmptyMessage = null,
    int MaxPdfRows = 500,
    bool IncludeSummaryRow = false,
    IReadOnlyDictionary<string, string?>? SummaryRow = null
);
