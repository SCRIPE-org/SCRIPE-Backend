using Core.Application.Abstractions;
using Core.Application.Common;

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
public sealed record GetHubActivitySummaryQuery : IQuery<Result<HubActivitySummaryResponse>>;
