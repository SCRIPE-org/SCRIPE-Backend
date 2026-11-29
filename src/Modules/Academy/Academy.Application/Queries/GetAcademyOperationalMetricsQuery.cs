using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.DTOs;

namespace Academy.Application.Queries;

/// <summary>
/// Query for source-backed Academy operational reporting metrics (A8).
/// Enforces tenant and branch boundaries, multi-sport athlete deduplication,
/// group fill ratios, and live session/attendance metrics.
/// </summary>
public sealed record GetAcademyOperationalMetricsQuery(
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? SeasonId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null
) : IQuery<Result<AcademyOperationalMetricsResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}
