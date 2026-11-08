using Core.Application.Abstractions;

namespace Academy.Application.DTOs;

public sealed record SportEnrollmentMetricDto(
    Guid SportId,
    string SportNameEn,
    string SportNameAr,
    int EnrollmentCount,
    int UniqueAthletesCount);

public sealed record ProgramEnrollmentMetricDto(
    Guid ProgramId,
    string ProgramNameEn,
    string ProgramNameAr,
    int EnrollmentCount);

public sealed record BranchEnrollmentMetricDto(
    Guid BranchId,
    int EnrollmentCount,
    int UniqueAthletesCount);

public sealed record SeasonEnrollmentMetricDto(
    Guid SeasonId,
    string SeasonNameEn,
    string SeasonNameAr,
    int EnrollmentCount);

public sealed record GroupDetailMetricDto(
    Guid GroupId,
    string GroupNameEn,
    string GroupNameAr,
    Guid OfferingId,
    string OfferingNameEn,
    Guid BranchId,
    int MinCapacity,
    int MaxCapacity,
    int ActiveMembers,
    decimal FillRatePercent,
    string Status);

public sealed record GroupUtilizationMetricDto(
    int TotalGroups,
    int TotalCapacity,
    int TotalActiveMembers,
    decimal AverageFillRatePercent,
    IReadOnlyList<GroupDetailMetricDto> Groups);

public sealed record TrialFunnelMetricDto(
    int TotalTrials,
    int RequestedCount,
    int ScheduledCount,
    int CompletedCount,
    int AcceptedCount,
    int RejectedCount,
    decimal ConversionRatePercent);

public sealed record FinancialReceivablesSnapshotDto(
    IReadOnlyList<AcademyFeesSummaryByCurrencyDto> CurrencySummaries,
    DateTime AsOfUtc);

public sealed record DeferredCodexMetricsDto(
    decimal? AttendanceRatePercent,
    decimal? CoachSessionWorkloadHours,
    decimal? SessionUtilizationRatePercent,
    string Status,
    string Reason,
    IReadOnlyList<string> ExpectedMetrics);

public sealed record MetricFreshnessMetadataDto(
    DateTime AsOfUtc,
    DateTime? TimeBoundaryStartUtc,
    DateTime? TimeBoundaryEndUtc,
    Guid TenantId,
    IReadOnlyList<Guid> ScopedBranchIds,
    IReadOnlyDictionary<string, string> DenominatorRules);

/// <summary>
/// Operational reporting metrics response for SCRIPE Academy (A8).
/// Sourced strictly from verifiable persistence records with effective-dated memberships,
/// multi-sport athlete deduplication, and explicitly deferred Codex S5/S6 metrics.
/// </summary>
public sealed record AcademyOperationalMetricsResponse(
    int TotalRegisteredAthletes,
    int UniqueAthletesWithEnrollments,
    int TotalEnrollmentsCount,
    int ActiveEnrollmentsCount,
    int TotalUniqueAthletes,
    int MultiSportAthletesCount,
    IReadOnlyDictionary<string, int> EnrollmentsByStatus,
    IReadOnlyList<SportEnrollmentMetricDto> EnrollmentsBySport,
    IReadOnlyList<ProgramEnrollmentMetricDto> EnrollmentsByProgram,
    IReadOnlyList<BranchEnrollmentMetricDto> EnrollmentsByBranch,
    IReadOnlyList<SeasonEnrollmentMetricDto> EnrollmentsBySeason,
    GroupUtilizationMetricDto GroupCapacityUtilization,
    TrialFunnelMetricDto TrialFunnel,
    FinancialReceivablesSnapshotDto FinancialReceivables,
    DeferredCodexMetricsDto DeferredCodexMetrics,
    MetricFreshnessMetadataDto Metadata);
