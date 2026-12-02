using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace Academy.Application.Queries;

/// <summary>
/// Authoritative handler for Academy operational metrics and reporting (A8).
/// Calculates source-backed metrics from verifiable persistence records with effective-dated
/// group occupancy, multi-sport deduplication, real bilingual sport names, and live session/attendance metrics.
/// </summary>
public sealed class GetAcademyOperationalMetricsQueryHandler
    : IRequestHandler<GetAcademyOperationalMetricsQuery, Result<AcademyOperationalMetricsResponse>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IAcademyRepository<TrainingSession> _sessionRepository;
    private readonly IAcademyRepository<SessionAttendance> _attendanceRepository;

    public GetAcademyOperationalMetricsQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ISender mediator,
        ICurrentUser currentUser,
        ISportsCoreContract sportsContract,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IAcademyRepository<TrainingSession> sessionRepository,
        IAcademyRepository<SessionAttendance> attendanceRepository
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _trialRepository = trialRepository;
        _athleteRepository = athleteRepository;
        _mediator = mediator;
        _currentUser = currentUser;
        _sportsContract = sportsContract;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _sessionRepository = sessionRepository;
        _attendanceRepository = attendanceRepository;
    }

    public async Task<Result<AcademyOperationalMetricsResponse>> Handle(
        GetAcademyOperationalMetricsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<AcademyOperationalMetricsResponse>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<AcademyOperationalMetricsResponse>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        // 1. Branch authorization check if specific branch requested
        if (
            request.BranchId.HasValue
            && request.BranchId.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedAdmin
        )
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<AcademyOperationalMetricsResponse>(
                    Error.Forbidden("Access to analytics in this branch is not authorized.")
                );
            }
        }

        // 2. Discover accessible offerings and athletes under tenant via IOperationalScopeAccessResolver
        var allOfferings = (
            await _offeringRepository.FindAsync(o => o.TenantId == tenantId && !o.IsDeleted, ct)
        ).ToList();
        var allAthletes = (
            await _athleteRepository.FindAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct)
        ).ToList();

        HashSet<Guid>? authorizedBranchIds = null;
        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            authorizedBranchIds = new HashSet<Guid> { request.BranchId.Value };
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            var candidateBranches = allOfferings
                .Select(o => o.BranchId)
                .Concat(
                    allAthletes
                        .Where(a => a.PrimaryBranchId.HasValue)
                        .Select(a => a.PrimaryBranchId!.Value)
                )
                .ToHashSet();

            authorizedBranchIds =
                candidateBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver.GetAccessibleBranchIdsAsync(
                            tenantId,
                            candidateBranches.ToList(),
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
        }

        var accessibleOfferings =
            authorizedBranchIds == null
                ? allOfferings
                : allOfferings.Where(o => authorizedBranchIds.Contains(o.BranchId)).ToList();

        if (request.ProgramId.HasValue && request.ProgramId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.ProgramId == request.ProgramId.Value)
                .ToList();
        }

        if (request.SeasonId.HasValue && request.SeasonId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.SeasonId == request.SeasonId.Value)
                .ToList();
        }

        var asOfUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(asOfUtc);
        var scopedBranches = accessibleOfferings.Select(o => o.BranchId).Distinct().ToList();

        var denominatorRules = new Dictionary<string, string>
        {
            ["TotalRegisteredAthletes"] =
                "Total athlete profiles registered in the tenant with primary branch or active offering enrollment within the authorized operational branch scope.",
            ["UniqueAthletesWithEnrollments"] =
                "Distinct AthleteId count among all historical and active enrollments in the authorized operational scope.",
            ["TotalUniqueAthletes"] =
                "Deduplicated count of distinct AthleteId among currently Active enrollments across all sports in the authorized operational scope.",
            ["ActiveEnrollmentsCount"] =
                "Total count of enrollments in Active status; one athlete can have multiple active enrollments.",
            ["MultiSportAthletesCount"] =
                "Unique athletes with active enrollments in offerings across two or more distinct sports.",
            ["GroupFillRatePercent"] =
                "Capacity-weighted group fill rate: Sum of effective-dated active memberships (StartDate <= today <= EndDate and Status == Active) across groups divided by sum of maximum group capacities. 0.0% when total capacity is 0.",
            ["TrialConversionRatePercent"] =
                "Admission decision conversion rate: Accepted trials divided by total decided trials (Accepted + Rejected). In-progress trials (Requested, Scheduled, Attended/Evaluated awaiting decision) are excluded from the conversion rate denominator.",
        };

        var metadata = new MetricFreshnessMetadataDto(
            AsOfUtc: asOfUtc,
            TimeBoundaryStartUtc: request.FromUtc,
            TimeBoundaryEndUtc: request.ToUtc,
            TenantId: tenantId,
            ScopedBranchIds: scopedBranches,
            DenominatorRules: denominatorRules
        );

        var emptySessionMetrics = new SessionAttendanceMetricsDto(
            AttendanceRatePercent: null,
            CoachSessionWorkloadHours: 0m,
            SessionUtilizationRatePercent: 0m,
            TotalScheduledSessions: 0,
            TotalCompletedSessions: 0,
            RecordedAttendanceCount: 0,
            PresentOrLateCount: 0,
            Status: "NO_SESSIONS",
            IncludedMetrics: new[]
            {
                "AttendanceRatePercent",
                "CoachSessionWorkloadHours",
                "SessionUtilizationRatePercent",
            }
        );

        if (accessibleOfferings.Count == 0)
        {
            var zeroOfferingRegisteredCount =
                authorizedBranchIds == null
                    ? allAthletes.Count
                    : allAthletes.Count(a =>
                        a.PrimaryBranchId.HasValue
                        && authorizedBranchIds.Contains(a.PrimaryBranchId.Value)
                    );

            return Result<AcademyOperationalMetricsResponse>.Success(
                new AcademyOperationalMetricsResponse(
                    TotalRegisteredAthletes: zeroOfferingRegisteredCount,
                    UniqueAthletesWithEnrollments: 0,
                    TotalEnrollmentsCount: 0,
                    ActiveEnrollmentsCount: 0,
                    TotalUniqueAthletes: 0,
                    MultiSportAthletesCount: 0,
                    EnrollmentsByStatus: new Dictionary<string, int>(),
                    EnrollmentsBySport: Array.Empty<SportEnrollmentMetricDto>(),
                    EnrollmentsByProgram: Array.Empty<ProgramEnrollmentMetricDto>(),
                    EnrollmentsByBranch: Array.Empty<BranchEnrollmentMetricDto>(),
                    EnrollmentsBySeason: Array.Empty<SeasonEnrollmentMetricDto>(),
                    GroupCapacityUtilization: new GroupUtilizationMetricDto(
                        0,
                        0,
                        0,
                        0m,
                        Array.Empty<GroupDetailMetricDto>()
                    ),
                    TrialFunnel: new TrialFunnelMetricDto(0, 0, 0, 0, 0, 0, 0m),
                    FinancialReceivables: new FinancialReceivablesSnapshotDto(
                        Array.Empty<AcademyFeesSummaryByCurrencyDto>(),
                        asOfUtc
                    ),
                    Metadata: metadata,
                    SessionMetrics: emptySessionMetrics
                )
            );
        }

        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);

        // Assignment scope guard for coaches without view-all permission
        IReadOnlySet<Guid>? assignedAthleteIds = null;
        HashSet<Guid>? assignedGroupIds = null;
        if (
            !_currentUser.IsSystemProtectedAdmin
            && _assignmentScopeGuard != null
            && _assignmentScopeGuard.IsAssignmentRestricted(
                "academy-overview.view",
                expansionPermission: null
            )
        )
        {
            assignedAthleteIds = await _assignmentScopeGuard.GetAssignedAthleteIdsAsync(
                tenantId,
                ct
            );
            assignedGroupIds = (
                await _assignmentScopeGuard.GetAssignedGroupIdsAsync(tenantId, ct)
            ).ToHashSet();
        }

        // 3. Load enrollments
        var allEnrollments = (
            await _enrollmentRepository.FindAsync(
                e => e.TenantId == tenantId && !e.IsDeleted && offeringIds.Contains(e.OfferingId),
                ct
            )
        ).ToList();

        if (assignedAthleteIds != null)
        {
            allEnrollments = allEnrollments
                .Where(e => assignedAthleteIds.Contains(e.AthleteId))
                .ToList();
        }

        if (request.FromUtc.HasValue)
        {
            allEnrollments = allEnrollments
                .Where(e => e.CreatedAt >= request.FromUtc.Value)
                .ToList();
        }

        if (request.ToUtc.HasValue)
        {
            allEnrollments = allEnrollments.Where(e => e.CreatedAt <= request.ToUtc.Value).ToList();
        }

        // 4. Compute unique athletes, total enrollments, and active enrollments
        var athleteIdsWithEnrollments = allEnrollments.Select(e => e.AthleteId).ToHashSet();
        int totalRegisteredAthletes;
        if (assignedAthleteIds != null)
        {
            totalRegisteredAthletes = allAthletes.Count(a => assignedAthleteIds.Contains(a.Id));
        }
        else if (authorizedBranchIds == null)
        {
            totalRegisteredAthletes = allAthletes.Count;
        }
        else
        {
            totalRegisteredAthletes = allAthletes.Count(a =>
                (
                    a.PrimaryBranchId.HasValue
                    && authorizedBranchIds.Contains(a.PrimaryBranchId.Value)
                ) || athleteIdsWithEnrollments.Contains(a.Id)
            );
        }

        var totalEnrollmentsCount = allEnrollments.Count;
        var uniqueAthletesWithEnrollments = athleteIdsWithEnrollments.Count;

        var activeEnrollments = allEnrollments
            .Where(e => e.Status == EnrollmentStatus.Active)
            .ToList();
        var totalUniqueAthletes = activeEnrollments.Select(e => e.AthleteId).Distinct().Count();
        var activeEnrollmentsCount = activeEnrollments.Count;

        // 5. Enrollments by status
        var enrollmentsByStatus = allEnrollments
            .GroupBy(e => e.Status.ToString())
            .ToDictionary(g => g.Key, g => g.Count());

        // 6. Programs, Seasons, and Bilingual Sport Catalog lookup
        var programIds = accessibleOfferings.Select(o => o.ProgramId).Distinct().ToHashSet();
        var programs = (
            await _programRepository.FindAsync(
                p => p.TenantId == tenantId && !p.IsDeleted && programIds.Contains(p.Id),
                ct
            )
        ).ToDictionary(p => p.Id);

        var seasonIds = accessibleOfferings.Select(o => o.SeasonId).Distinct().ToHashSet();
        var seasons = (
            await _seasonRepository.FindAsync(
                s => s.TenantId == tenantId && !s.IsDeleted && seasonIds.Contains(s.Id),
                ct
            )
        ).ToDictionary(s => s.Id);

        var sportCatalog = new Dictionary<Guid, SportDto>();
        var sportsResult = await _sportsContract.GetActiveSportsAsync(ct);
        if (!sportsResult.IsSuccess)
        {
            return Result.Failure<AcademyOperationalMetricsResponse>(sportsResult.Error);
        }

        foreach (var s in sportsResult.Value)
        {
            sportCatalog[s.Id] = s;
        }

        // Compute multi-sport participation count
        var multiSportAthletesCount = activeEnrollments
            .Select(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                var sportId =
                    off != null && programs.TryGetValue(off.ProgramId, out var prog)
                        ? prog.SportId
                        : Guid.Empty;
                return new { e.AthleteId, SportId = sportId };
            })
            .Where(x => x.SportId != Guid.Empty)
            .GroupBy(x => x.AthleteId)
            .Count(g => g.Select(x => x.SportId).Distinct().Count() > 1);

        // 7. Enrollments by program
        var enrollmentsByProgram = allEnrollments
            .GroupBy(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                return off?.ProgramId ?? Guid.Empty;
            })
            .Where(g => g.Key != Guid.Empty && programs.ContainsKey(g.Key))
            .Select(g =>
            {
                var prog = programs[g.Key];
                return new ProgramEnrollmentMetricDto(
                    ProgramId: prog.Id,
                    ProgramNameEn: prog.NameEn,
                    ProgramNameAr: prog.NameAr,
                    EnrollmentCount: g.Count()
                );
            })
            .OrderByDescending(p => p.EnrollmentCount)
            .ToList();

        // 8. Enrollments by sport (with real bilingual names from SportsCore)
        var enrollmentsBySport = allEnrollments
            .GroupBy(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                if (off != null && programs.TryGetValue(off.ProgramId, out var prog))
                {
                    return prog.SportId;
                }
                return Guid.Empty;
            })
            .Where(g => g.Key != Guid.Empty)
            .Select(g =>
            {
                sportCatalog.TryGetValue(g.Key, out var sport);
                var sportNameEn = sport?.NameEn ?? "Sport";
                var sportNameAr = sport?.NameAr ?? "الرياضة";

                return new SportEnrollmentMetricDto(
                    SportId: g.Key,
                    SportNameEn: sportNameEn,
                    SportNameAr: sportNameAr,
                    EnrollmentCount: g.Count(),
                    UniqueAthletesCount: g.Select(e => e.AthleteId).Distinct().Count()
                );
            })
            .OrderByDescending(s => s.EnrollmentCount)
            .ToList();

        // 9. Enrollments by branch
        var enrollmentsByBranch = allEnrollments
            .GroupBy(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                return off?.BranchId ?? Guid.Empty;
            })
            .Where(g => g.Key != Guid.Empty)
            .Select(g => new BranchEnrollmentMetricDto(
                BranchId: g.Key,
                EnrollmentCount: g.Count(),
                UniqueAthletesCount: g.Select(e => e.AthleteId).Distinct().Count()
            ))
            .OrderByDescending(b => b.EnrollmentCount)
            .ToList();

        // 10. Enrollments by season
        var enrollmentsBySeason = allEnrollments
            .GroupBy(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                return off?.SeasonId ?? Guid.Empty;
            })
            .Where(g => g.Key != Guid.Empty && seasons.ContainsKey(g.Key))
            .Select(g =>
            {
                var s = seasons[g.Key];
                return new SeasonEnrollmentMetricDto(
                    SeasonId: s.Id,
                    SeasonNameEn: s.NameEn,
                    SeasonNameAr: s.NameAr,
                    EnrollmentCount: g.Count()
                );
            })
            .OrderByDescending(s => s.EnrollmentCount)
            .ToList();

        // 11. Group capacity utilization with effective-dated active memberships
        var groups = (
            await _groupRepository.FindAsync(
                g => g.TenantId == tenantId && !g.IsDeleted && offeringIds.Contains(g.OfferingId),
                ct
            )
        ).ToList();

        if (assignedGroupIds != null)
        {
            groups = groups.Where(g => assignedGroupIds.Contains(g.Id)).ToList();
        }

        var groupIds = groups.Select(g => g.Id).ToHashSet();
        var allMemberships = await _membershipRepository.FindAsync(
            m => m.TenantId == tenantId && !m.IsDeleted && groupIds.Contains(m.GroupId),
            ct
        );

        var effectiveActiveMemberships = allMemberships
            .Where(m =>
                m.Status == GroupMembershipStatus.Active
                && m.StartDate <= today
                && (!m.EndDate.HasValue || m.EndDate.Value >= today)
            )
            .ToList();

        var membershipCountByGroup = effectiveActiveMemberships
            .GroupBy(m => m.GroupId)
            .ToDictionary(g => g.Key, g => g.Count());

        var groupDetails = new List<GroupDetailMetricDto>();
        var totalCapacity = 0;
        var totalActiveMembers = 0;

        foreach (var group in groups)
        {
            offeringLookup.TryGetValue(group.OfferingId, out var off);
            membershipCountByGroup.TryGetValue(group.Id, out var activeCount);

            var fillRate =
                group.MaxCapacity > 0
                    ? Math.Round((decimal)activeCount * 100m / group.MaxCapacity, 1)
                    : 0m;

            totalCapacity += group.MaxCapacity;
            totalActiveMembers += activeCount;

            groupDetails.Add(
                new GroupDetailMetricDto(
                    GroupId: group.Id,
                    GroupNameEn: group.NameEn,
                    GroupNameAr: group.NameAr,
                    OfferingId: group.OfferingId,
                    OfferingNameEn: off?.NameEn ?? "Unknown Offering",
                    BranchId: off?.BranchId ?? Guid.Empty,
                    MinCapacity: group.MinCapacity,
                    MaxCapacity: group.MaxCapacity,
                    ActiveMembers: activeCount,
                    FillRatePercent: fillRate,
                    Status: group.Status.ToString(),
                    OfferingNameAr: off?.NameAr ?? string.Empty
                )
            );
        }

        var averageFillRate =
            totalCapacity > 0
                ? Math.Round((decimal)totalActiveMembers * 100m / totalCapacity, 1)
                : 0m;

        var groupUtilization = new GroupUtilizationMetricDto(
            TotalGroups: groups.Count,
            TotalCapacity: totalCapacity,
            TotalActiveMembers: totalActiveMembers,
            AverageFillRatePercent: averageFillRate,
            Groups: groupDetails
        );

        // 12. Trial funnel
        var trials = (
            await _trialRepository.FindAsync(
                t => t.TenantId == tenantId && !t.IsDeleted && offeringIds.Contains(t.OfferingId),
                ct
            )
        ).ToList();

        if (assignedAthleteIds != null)
        {
            trials = trials.Where(t => assignedAthleteIds.Contains(t.AthleteId)).ToList();
        }

        var requestedTrials = trials.Count(t => t.Status == TrialStatus.Requested);
        var scheduledTrials = trials.Count(t => t.Status == TrialStatus.Scheduled);
        var attendedTrials = trials.Count(t =>
            t.Status == TrialStatus.Attended || t.Status == TrialStatus.Evaluated
        );
        var acceptedTrials = trials.Count(t => t.Status == TrialStatus.Accepted);
        var rejectedTrials = trials.Count(t => t.Status == TrialStatus.Rejected);

        var decidedTrials = acceptedTrials + rejectedTrials;
        var conversionRate =
            decidedTrials > 0 ? Math.Round((decimal)acceptedTrials * 100m / decidedTrials, 1) : 0m;

        var trialFunnel = new TrialFunnelMetricDto(
            TotalTrials: trials.Count,
            RequestedCount: requestedTrials,
            ScheduledCount: scheduledTrials,
            CompletedCount: attendedTrials,
            AcceptedCount: acceptedTrials,
            RejectedCount: rejectedTrials,
            ConversionRatePercent: conversionRate
        );

        // 13. Financial snapshot (reconciled through A7 query)
        var feesQuery = new GetAcademyFeesReceivablesQuery(
            BranchId: request.BranchId,
            ProgramId: request.ProgramId,
            OfferingId: null,
            BillingStatus: null,
            CurrencyCode: null,
            OverdueOnly: null,
            PayerPartyId: null,
            Page: 1,
            PageSize: 100
        );

        var feesResult = await _mediator.Send(feesQuery, ct);
        var currencySummaries =
            feesResult.IsSuccess && feesResult.Value != null
                ? feesResult.Value.Summaries
                : Array.Empty<AcademyFeesSummaryByCurrencyDto>();

        var financialReceivables = new FinancialReceivablesSnapshotDto(currencySummaries, asOfUtc);

        // 14. Live Training Sessions & Attendance metrics
        var sessions = (
            await _sessionRepository.FindAsync(
                s => s.TenantId == tenantId && !s.IsDeleted && offeringIds.Contains(s.OfferingId),
                ct
            )
        ).ToList();

        if (assignedGroupIds != null)
        {
            sessions = sessions.Where(s => assignedGroupIds.Contains(s.GroupId)).ToList();
        }

        if (request.FromUtc.HasValue)
        {
            sessions = sessions.Where(s => s.StartUtc >= request.FromUtc.Value).ToList();
        }

        if (request.ToUtc.HasValue)
        {
            sessions = sessions.Where(s => s.StartUtc <= request.ToUtc.Value).ToList();
        }

        var scheduledCount = sessions.Count(s => s.Status == TrainingSessionStatus.Scheduled);
        var completedCount = sessions.Count(s => s.Status == TrainingSessionStatus.Completed);
        var activeSessions = sessions
            .Where(s => s.Status != TrainingSessionStatus.Cancelled)
            .ToList();
        var sessionHours = Math.Round(
            activeSessions.Sum(s => (decimal)(s.EndUtc - s.StartUtc).TotalHours),
            2
        );
        var sessionUtil =
            activeSessions.Count > 0
                ? Math.Round((decimal)completedCount * 100m / activeSessions.Count, 1)
                : 0m;

        var sessionIds = sessions.Select(s => s.Id).ToHashSet();
        var attendanceRows =
            sessionIds.Count == 0
                ? new List<SessionAttendance>()
                : (
                    await _attendanceRepository.FindAsync(
                        a =>
                            a.TenantId == tenantId
                            && !a.IsDeleted
                            && sessionIds.Contains(a.SessionId),
                        ct
                    )
                ).ToList();

        var recordedRows = attendanceRows
            .Where(a => a.Status != AttendanceStatus.Scheduled)
            .ToList();
        var presentOrLate = recordedRows.Count(a =>
            a.Status == AttendanceStatus.Present
            || a.Status == AttendanceStatus.Late
            || a.Status == AttendanceStatus.Remote
        );

        decimal? attendanceRate =
            recordedRows.Count > 0
                ? Math.Round((decimal)presentOrLate * 100m / recordedRows.Count, 1)
                : null;

        var sessionMetrics = new SessionAttendanceMetricsDto(
            AttendanceRatePercent: attendanceRate,
            CoachSessionWorkloadHours: sessionHours,
            SessionUtilizationRatePercent: sessionUtil,
            TotalScheduledSessions: scheduledCount,
            TotalCompletedSessions: completedCount,
            RecordedAttendanceCount: recordedRows.Count,
            PresentOrLateCount: presentOrLate,
            Status: sessions.Count > 0 ? "INTEGRATED" : "NO_SESSIONS",
            IncludedMetrics: new[]
            {
                "AttendanceRatePercent",
                "CoachSessionWorkloadHours",
                "SessionUtilizationRatePercent",
            }
        );

        return Result<AcademyOperationalMetricsResponse>.Success(
            new AcademyOperationalMetricsResponse(
                TotalRegisteredAthletes: totalRegisteredAthletes,
                UniqueAthletesWithEnrollments: uniqueAthletesWithEnrollments,
                TotalEnrollmentsCount: totalEnrollmentsCount,
                ActiveEnrollmentsCount: activeEnrollmentsCount,
                TotalUniqueAthletes: totalUniqueAthletes,
                MultiSportAthletesCount: multiSportAthletesCount,
                EnrollmentsByStatus: enrollmentsByStatus,
                EnrollmentsBySport: enrollmentsBySport,
                EnrollmentsByProgram: enrollmentsByProgram,
                EnrollmentsByBranch: enrollmentsByBranch,
                EnrollmentsBySeason: enrollmentsBySeason,
                GroupCapacityUtilization: groupUtilization,
                TrialFunnel: trialFunnel,
                FinancialReceivables: financialReceivables,
                Metadata: metadata,
                SessionMetrics: sessionMetrics
            )
        );
    }
}
