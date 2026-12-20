using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetReportPreference;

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
) : IQuery<Result<ReportPreferenceResponse>>, IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission =>
        "revenue_analytics.manage_reports";

    public byte[]? RowVersion { get; set; }
}
