using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

namespace Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

/// <summary>
/// Generate on-demand analytics PDF report.
/// Returns file bytes with all analytics sections.
/// </summary>
public sealed record GenerateAnalyticsReportCommand(
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    string Currency
) : IQuery<Result<byte[]>>, IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission =>
        "revenue_analytics.manage_reports";
}
