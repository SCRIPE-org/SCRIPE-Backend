using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Analytics.ExportAnalytics;

/// <summary>
/// Export analytics data in requested format (CSV, XLSX, PDF).
/// Returns file bytes.
/// </summary>
public sealed record ExportAnalyticsCommand(
    string Format,
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    bool IncludeMrrMovement,
    bool IncludeCohort,
    bool IncludeHealth,
    bool IncludeForecast
) : IQuery<Result<byte[]>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.export";
}
