using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

/// <summary>
/// Authoritative handler for Academy operational metrics and reporting (A8).
/// Calculates source-backed metrics from verifiable persistence records with effective-dated
/// group occupancy and multi-sport deduplication.
/// Never fabricates attendance rates or coach workloads that depend on unfinished Codex S5/S6 modules.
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
    private readonly IAcademyCodexSessionContract? _sessionContract;
    private readonly IAcademyCodexAttendanceContract? _attendanceContract;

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
        IAcademyCodexSessionContract? sessionContract = null,
        IAcademyCodexAttendanceContract? attendanceContract = null)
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
        _sessionContract = sessionContract;
        _attendanceContract = attendanceContract;
    }

    public async Task<Result<AcademyOperationalMetricsResponse>> Handle(GetAcademyOperationalMetricsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AcademyOperationalMetricsResponse>(
                Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        // 1. Branch authorization check if specific branch requested
        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            if (!MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
            {
                return Result.Failure<AcademyOperationalMetricsResponse>(
                    Error.Forbidden("Access to analytics in this branch is not authorized."));
            }
        }

        // 2. Discover accessible offerings under tenant
        var allOfferings = await _offeringRepository.FindAsync(o => o.TenantId == tenantId, ct);
        var accessibleOfferings = allOfferings
            .Where(o => MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, o.BranchId))
            .ToList();

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.BranchId == request.BranchId.Value).ToList();
        }

        if (request.ProgramId.HasValue && request.ProgramId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.ProgramId == request.ProgramId.Value).ToList();
        }

        if (request.SeasonId.HasValue && request.SeasonId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings.Where(o => o.SeasonId == request.SeasonId.Value).ToList();
        }

        var asOfUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(asOfUtc);
        var scopedBranches = accessibleOfferings.Select(o => o.BranchId).Distinct().ToList();

        var denominatorRules = new Dictionary<string, string>
        {
            ["TotalRegisteredAthletes"] = "Total athlete profiles registered in the tenant with primary branch or active offering enrollment within the authorized operational branch scope.",
            ["UniqueAthletesWithEnrollments"] = "Distinct AthleteId count among all historical and active enrollments in the authorized operational scope.",
            ["TotalUniqueAthletes"] = "Deduplicated count of distinct AthleteId among currently Active enrollments across all sports in the authorized operational scope.",
            ["ActiveEnrollmentsCount"] = "Total count of enrollments in Active status; one athlete can have multiple active enrollments.",
            ["MultiSportAthletesCount"] = "Unique athletes with active enrollments in offerings across two or more distinct sports.",
            ["GroupFillRatePercent"] = "Capacity-weighted group fill rate: Sum of effective-dated active memberships (StartDate <= today <= EndDate and Status == Active) across groups divided by sum of maximum group capacities. 0.0% when total capacity is 0.",
            ["TrialConversionRatePercent"] = "Admission decision conversion rate: Accepted trials divided by total decided trials (Accepted + Rejected). In-progress trials (Requested, Scheduled, Attended/Evaluated awaiting decision) are excluded from the conversion rate denominator."
        };

        var metadata = new MetricFreshnessMetadataDto(
            AsOfUtc: asOfUtc,
            TimeBoundaryStartUtc: request.FromUtc,
            TimeBoundaryEndUtc: request.ToUtc,
            TenantId: tenantId,
            ScopedBranchIds: scopedBranches,
            DenominatorRules: denominatorRules
        );

        var deferredCodexMetrics = new DeferredCodexMetricsDto(
            AttendanceRatePercent: null,
            CoachSessionWorkloadHours: null,
            SessionUtilizationRatePercent: null,
            Status: "DEFERRED_PENDING_CODEX_S5_S6",
            Reason: "Attendance tracking and coach session workload depend on Codex S5 Training Sessions and S6 Attendance modules currently in development. Metrics remain safely withheld until verified integration contracts are delivered.",
            ExpectedMetrics: new[] { "AttendanceRatePercent", "CoachSessionWorkloadHours", "SessionUtilizationRatePercent" }
        );

        // Determine authorized operational branch set for the actor
        bool isExplicitBranchQuery = request.BranchId.HasValue && request.BranchId.Value != Guid.Empty;
        bool isTenantWideActor = MultiBranchScopeEvaluator.HasTenantWideBranchAccess(_currentUser, tenantId);

        HashSet<Guid>? authorizedBranchIds = null;
        if (isExplicitBranchQuery)
        {
            authorizedBranchIds = new HashSet<Guid> { request.BranchId!.Value };
        }
        else if (!isTenantWideActor)
        {
            authorizedBranchIds = new HashSet<Guid>();
            var claimBranch = _currentUser.GetClaim("branch_id");
            if (!string.IsNullOrWhiteSpace(claimBranch) && Guid.TryParse(claimBranch, out var claimBId))
            {
                if (MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, claimBId))
                {
                    authorizedBranchIds.Add(claimBId);
                }
            }

            foreach (var off in allOfferings)
            {
                if (MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, off.BranchId))
                {
                    authorizedBranchIds.Add(off.BranchId);
                }
            }
        }

        // Load all athlete records under this tenant
        var allAthletes = await _athleteRepository.FindAsync(a => a.TenantId == tenantId, ct);

        if (!isExplicitBranchQuery && !isTenantWideActor && authorizedBranchIds != null)
        {
            foreach (var ath in allAthletes)
            {
                if (ath.PrimaryBranchId.HasValue && MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, ath.PrimaryBranchId.Value))
                {
                    authorizedBranchIds.Add(ath.PrimaryBranchId.Value);
                }
            }
        }

        if (accessibleOfferings.Count == 0)
        {
            var zeroOfferingRegisteredCount = authorizedBranchIds == null
                ? allAthletes.Count
                : allAthletes.Count(a => a.PrimaryBranchId.HasValue && authorizedBranchIds.Contains(a.PrimaryBranchId.Value));

            return Result<AcademyOperationalMetricsResponse>.Success(new AcademyOperationalMetricsResponse(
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
                GroupCapacityUtilization: new GroupUtilizationMetricDto(0, 0, 0, 0m, Array.Empty<GroupDetailMetricDto>()),
                TrialFunnel: new TrialFunnelMetricDto(0, 0, 0, 0, 0, 0, 0m),
                FinancialReceivables: new FinancialReceivablesSnapshotDto(Array.Empty<AcademyFeesSummaryByCurrencyDto>(), asOfUtc),
                DeferredCodexMetrics: deferredCodexMetrics,
                Metadata: metadata
            ));
        }

        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);

        // 3. Load enrollments
        var allEnrollments = await _enrollmentRepository.FindAsync(
            e => e.TenantId == tenantId && offeringIds.Contains(e.OfferingId),
            ct
        );

        if (request.FromUtc.HasValue)
        {
            allEnrollments = allEnrollments.Where(e => e.CreatedAt >= request.FromUtc.Value).ToList();
        }

        if (request.ToUtc.HasValue)
        {
            allEnrollments = allEnrollments.Where(e => e.CreatedAt <= request.ToUtc.Value).ToList();
        }

        // 4. Compute unique athletes, total enrollments, and active enrollments
        var athleteIdsWithEnrollments = allEnrollments.Select(e => e.AthleteId).ToHashSet();
        var totalRegisteredAthletes = authorizedBranchIds == null
            ? allAthletes.Count
            : allAthletes.Count(a => (a.PrimaryBranchId.HasValue && authorizedBranchIds.Contains(a.PrimaryBranchId.Value)) ||
                                     athleteIdsWithEnrollments.Contains(a.Id));

        var totalEnrollmentsCount = allEnrollments.Count;
        var uniqueAthletesWithEnrollments = athleteIdsWithEnrollments.Count;

        var activeEnrollments = allEnrollments.Where(e => e.Status == EnrollmentStatus.Active).ToList();
        var totalUniqueAthletes = activeEnrollments.Select(e => e.AthleteId).Distinct().Count();
        var activeEnrollmentsCount = activeEnrollments.Count;

        // 5. Enrollments by status
        var enrollmentsByStatus = allEnrollments
            .GroupBy(e => e.Status.ToString())
            .ToDictionary(g => g.Key, g => g.Count());

        // 6. Programs and Seasons lookup
        var programIds = accessibleOfferings.Select(o => o.ProgramId).Distinct().ToHashSet();
        var programs = (await _programRepository.FindAsync(p => p.TenantId == tenantId && programIds.Contains(p.Id), ct))
            .ToDictionary(p => p.Id);

        var seasonIds = accessibleOfferings.Select(o => o.SeasonId).Distinct().ToHashSet();
        var seasons = (await _seasonRepository.FindAsync(s => s.TenantId == tenantId && seasonIds.Contains(s.Id), ct))
            .ToDictionary(s => s.Id);

        // Compute multi-sport participation count
        var multiSportAthletesCount = activeEnrollments
            .Select(e =>
            {
                offeringLookup.TryGetValue(e.OfferingId, out var off);
                var sportId = off != null && programs.TryGetValue(off.ProgramId, out var prog)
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

        // 8. Enrollments by sport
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
                var sampleProg = programs.Values.FirstOrDefault(p => p.SportId == g.Key);
                var sportNameEn = sampleProg?.SportId.ToString() ?? "Sport";
                var sportNameAr = sampleProg?.SportId.ToString() ?? "الرياضة";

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
        var groups = await _groupRepository.FindAsync(
            g => g.TenantId == tenantId && offeringIds.Contains(g.OfferingId),
            ct
        );

        var groupIds = groups.Select(g => g.Id).ToHashSet();
        var allMemberships = await _membershipRepository.FindAsync(
            m => m.TenantId == tenantId && groupIds.Contains(m.GroupId),
            ct
        );

        // Effective-dated active memberships: Status is Active and StartDate <= today <= EndDate
        var effectiveActiveMemberships = allMemberships
            .Where(m => m.Status == GroupMembershipStatus.Active &&
                        m.StartDate <= today &&
                        (!m.EndDate.HasValue || m.EndDate.Value >= today))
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

            var fillRate = group.MaxCapacity > 0
                ? Math.Round((decimal)activeCount * 100m / group.MaxCapacity, 1)
                : 0m;

            totalCapacity += group.MaxCapacity;
            totalActiveMembers += activeCount;

            groupDetails.Add(new GroupDetailMetricDto(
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
                Status: group.Status.ToString()
            ));
        }

        var averageFillRate = totalCapacity > 0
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
        var trials = await _trialRepository.FindAsync(
            t => t.TenantId == tenantId && offeringIds.Contains(t.OfferingId),
            ct
        );

        var requestedTrials = trials.Count(t => t.Status == TrialStatus.Requested);
        var scheduledTrials = trials.Count(t => t.Status == TrialStatus.Scheduled);
        var attendedTrials = trials.Count(t => t.Status == TrialStatus.Attended || t.Status == TrialStatus.Evaluated);
        var acceptedTrials = trials.Count(t => t.Status == TrialStatus.Accepted);
        var rejectedTrials = trials.Count(t => t.Status == TrialStatus.Rejected);

        // Admission decisions conversion rate: Accepted / (Accepted + Rejected)
        var decidedTrials = acceptedTrials + rejectedTrials;
        var conversionRate = decidedTrials > 0
            ? Math.Round((decimal)acceptedTrials * 100m / decidedTrials, 1)
            : 0m;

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
            PageSize: 1000
        );

        var feesResult = await _mediator.Send(feesQuery, ct);
        var currencySummaries = feesResult.IsSuccess && feesResult.Value != null
            ? feesResult.Value.Summaries
            : Array.Empty<AcademyFeesSummaryByCurrencyDto>();

        var financialReceivables = new FinancialReceivablesSnapshotDto(currencySummaries, asOfUtc);

        // 14. Integrated Codex S5 / S6 metrics (when contracts registered)
        if (_sessionContract != null && _attendanceContract != null)
        {
            var queryFrom = request.FromUtc ?? asOfUtc.AddMonths(-1);
            var queryTo = request.ToUtc ?? asOfUtc;

            int totalExpectedEntries = 0;
            int totalPresentEntries = 0;
            foreach (var group in groups)
            {
                var attResult = await _attendanceContract.GetAttendanceRatesByGroupAsync(tenantId, group.Id, queryFrom, queryTo, ct);
                if (attResult.IsSuccess && attResult.Value != null)
                {
                    totalExpectedEntries += attResult.Value.TotalExpectedEntries;
                    totalPresentEntries += attResult.Value.PresentEntries;
                }
            }

            var overallAttendanceRate = totalExpectedEntries > 0
                ? Math.Round((decimal)totalPresentEntries * 100m / totalExpectedEntries, 1)
                : 0m;

            int totalSessions = 0;
            int completedSessions = 0;
            decimal totalSessionHours = 0m;
            foreach (var off in accessibleOfferings)
            {
                var sessResult = await _sessionContract.GetSessionsByOfferingAsync(tenantId, off.Id, queryFrom, queryTo, ct);
                if (sessResult.IsSuccess && sessResult.Value != null)
                {
                    totalSessions += sessResult.Value.Count;
                    completedSessions += sessResult.Value.Count(s => s.Status == "Completed");
                    totalSessionHours += sessResult.Value.Sum(s => (decimal)(s.EndTimeUtc - s.StartTimeUtc).TotalHours);
                }
            }

            var sessionUtilizationRate = totalSessions > 0
                ? Math.Round((decimal)completedSessions * 100m / totalSessions, 1)
                : 0m;

            deferredCodexMetrics = new DeferredCodexMetricsDto(
                AttendanceRatePercent: overallAttendanceRate,
                CoachSessionWorkloadHours: Math.Round(totalSessionHours, 2),
                SessionUtilizationRatePercent: sessionUtilizationRate,
                Status: "INTEGRATED",
                Reason: "Integrated with live Codex S5 Training Sessions and S6 Attendance persistence.",
                ExpectedMetrics: new[] { "AttendanceRatePercent", "CoachSessionWorkloadHours", "SessionUtilizationRatePercent" }
            );
        }

        return Result<AcademyOperationalMetricsResponse>.Success(new AcademyOperationalMetricsResponse(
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
            DeferredCodexMetrics: deferredCodexMetrics,
            Metadata: metadata
        ));
    }
}
