namespace Core.Application.Documents;

/// <summary>
/// Summary KPI metric card rendered at the top of executive/operational reports.
/// </summary>
public sealed record ReportKpiCard(
    string Label,
    string Value,
    string? DeltaText = null,
    string? AccentHex = null,
    bool IsPositiveTrend = true,
    bool IsAlert = false
);
