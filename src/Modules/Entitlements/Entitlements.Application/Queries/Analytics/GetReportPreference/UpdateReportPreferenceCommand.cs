using Entitlements.Application.Queries.Analytics.GetReportPreference;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Update admin's report preference.
/// </summary>
public sealed record UpdateReportPreferenceCommand(
    string Cadence,
    string? Email,
    bool IncludeTenantBreakdown,
    bool IncludeCohortAnalysis,
    bool IncludeHealthScores,
    bool IncludeForecasting,
    string Currency
) : IQuery<Result<ReportPreferenceResponse>>
{ public byte[]? RowVersion { get; set; } }
