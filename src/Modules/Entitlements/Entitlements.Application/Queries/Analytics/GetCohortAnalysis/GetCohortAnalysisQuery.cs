using Entitlements.Application.Queries.Analytics.GetCohortAnalysis;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetCohortAnalysis;

/// <summary>
/// Get cohort retention matrix.
/// </summary>
public sealed record GetCohortAnalysisQuery(
    DateTime? CohortStart,
    DateTime? CohortEnd,
    Guid? TenantId
) : IQuery<Result<CohortAnalysisResponse>>;
