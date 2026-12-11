namespace Core.Application.Documents;

/// <summary>
/// Column specification for structured report table sections.
/// </summary>
public sealed record ReportColumnSpec(
    string Key,
    string HeaderEn,
    string HeaderAr,
    ReportColumnKind Kind = ReportColumnKind.Text,
    string? CurrencyCode = null,
    float RelativeWidth = 1f,
    bool AlignRight = false,
    bool IsBold = false
);
