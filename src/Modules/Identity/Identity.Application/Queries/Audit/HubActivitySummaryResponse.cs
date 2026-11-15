namespace Identity.Application.Queries.Audit;

/// <summary>
/// Response DTO for the Hub activity side panel.
/// </summary>
/// <param name="TodayActionCount">Number of audit events today (UTC).</param>
/// <param name="TodayModuleCount">Number of distinct modules with activity today.</param>
/// <param name="YesterdayActionCount">Number of audit events yesterday (UTC) — for trend calculation.</param>
/// <param name="RecentItems">Recent entity-change events (Create, Update, Delete) — last 4.</param>
public sealed record HubActivitySummaryResponse(
    int TodayActionCount,
    int TodayModuleCount,
    int YesterdayActionCount,
    IReadOnlyList<HubRecentItemResponse> RecentItems
);
