using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Lightweight query for the Hub page side panel:
///  - Today's action count + distinct module count
///  - Yesterday's action count (for ±% trend)
///  - Last 4 recent entity-change events
///
/// No permission required beyond being authenticated — the data is already
/// scoped to the current admin's tenant context by IDataScopeService.
/// </summary>
public sealed record GetHubActivitySummaryQuery : IRequest<Result<HubActivitySummaryResponse>>;

/// <summary>
/// Response DTO for the Hub activity side panel.
/// </summary>
public sealed record HubActivitySummaryResponse(
    /// <summary>Number of audit events today (UTC).</summary>
    int TodayActionCount,
    /// <summary>Number of distinct modules with activity today.</summary>
    int TodayModuleCount,
    /// <summary>Number of audit events yesterday (UTC) — for trend calculation.</summary>
    int YesterdayActionCount,
    /// <summary>Recent entity-change events (Create, Update, Delete) — last 4.</summary>
    IReadOnlyList<HubRecentItemResponse> RecentItems
);

/// <summary>
/// A single recent activity item for the Hub.
/// </summary>
public sealed record HubRecentItemResponse(
    /// <summary>What happened: Create, Update, Delete, Login, etc.</summary>
    string EventType,
    /// <summary>Entity type: Admin, Role, Tenant, Invoice, etc.</summary>
    string? EntityType,
    /// <summary>Module that generated this event.</summary>
    string? ModuleTag,
    /// <summary>Username who performed the action.</summary>
    string? Username,
    /// <summary>Timestamp (UTC).</summary>
    DateTime Timestamp
);
