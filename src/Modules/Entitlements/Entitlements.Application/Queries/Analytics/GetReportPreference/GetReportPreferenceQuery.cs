using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetReportPreference;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Analytics.GetReportPreference;

/// <summary>
/// Get admin's report preference.
/// </summary>
public sealed record GetReportPreferenceQuery() : IQuery<Result<ReportPreferenceResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.manage_reports";
}
