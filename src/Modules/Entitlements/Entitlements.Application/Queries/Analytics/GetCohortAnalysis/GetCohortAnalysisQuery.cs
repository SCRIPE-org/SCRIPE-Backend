using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetCohortAnalysis;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Analytics.GetCohortAnalysis;

/// <summary>
/// Get cohort retention matrix.
/// </summary>
public sealed record GetCohortAnalysisQuery(
    DateTime? CohortStart,
    DateTime? CohortEnd,
    Guid? TenantId
) : IQuery<Result<CohortAnalysisResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.view";
}
