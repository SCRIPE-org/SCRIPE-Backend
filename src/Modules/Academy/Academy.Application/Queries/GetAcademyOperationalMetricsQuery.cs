using AstraFlow.Mediator;
using Core.Application.Common;
using Academy.Application.DTOs;

namespace Academy.Application.Queries;

/// <summary>
/// Query for source-backed Academy operational reporting metrics (A8).
/// Enforces tenant and branch boundaries, multi-sport athlete deduplication,
/// group fill ratios, and explicit deferred status for Codex S5/S6 metrics.
/// </summary>
public sealed record GetAcademyOperationalMetricsQuery(
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? SeasonId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null
) : IRequest<Result<AcademyOperationalMetricsResponse>>;
