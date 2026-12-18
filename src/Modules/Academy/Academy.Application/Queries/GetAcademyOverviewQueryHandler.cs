using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for GetAcademyOverviewQuery.
/// Validates tenant context, branch scope, live quotas, and returns truthful operational setup state.
/// </summary>
public sealed class GetAcademyOverviewQueryHandler
    : IRequestHandler<GetAcademyOverviewQuery, Result<AcademyOverviewResponse>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IAcademyOverviewReadRepository? _overviewReadRepository;

    public GetAcademyOverviewQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver scopeResolver,
        IIdEncryptionService idEncryption,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IAcademyOverviewReadRepository? overviewReadRepository = null
    )
    {
        _programRepository = programRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _l = localizer;
        _enrollmentRepository = enrollmentRepository;
        _trialRepository = trialRepository;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
        _idEncryption = idEncryption;
        _assignmentScopeGuard = assignmentScopeGuard;
        _overviewReadRepository = overviewReadRepository;
    }

    public async Task<Result<AcademyOverviewResponse>> Handle(
        GetAcademyOverviewQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<AcademyOverviewResponse>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<AcademyOverviewResponse>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var activeProgramsCount = await _programRepository.CountAsync(
            p => p.TenantId == tenantId && !p.IsDeleted && p.Status == ProgramStatus.Published,
            ct
        );
        var totalProgramsCount = await _programRepository.CountAsync(
            p => p.TenantId == tenantId && !p.IsDeleted,
            ct
        );

        int activeOfferingsCount;
        int activeEnrolledAthletesCount;
        int pendingTrialsCount;

        if (_overviewReadRepository != null)
        {
            var offeringRows = await _overviewReadRepository.GetOfferingsBranchAndStatusAsync(
                tenantId,
                ct
            );

            HashSet<Guid>? accessibleBranches = null;
            if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
            {
                var distinctBranches = offeringRows.Select(o => o.BranchId).Distinct().ToList();
                accessibleBranches =
                    distinctBranches.Count == 0
                        ? new HashSet<Guid>()
                        : (
                            await _scopeResolver.GetAccessibleBranchIdsAsync(
                                tenantId,
                                distinctBranches,
                                "branches.scope-override",
                                ct
                            )
                        ).ToHashSet();
            }

            var scopedOfferings =
                accessibleBranches != null
                    ? offeringRows.Where(o => accessibleBranches.Contains(o.BranchId)).ToList()
                    : offeringRows.ToList();
            var scopedOfferingIds =
                accessibleBranches != null ? scopedOfferings.Select(o => o.Id).ToList() : null;

            activeOfferingsCount = scopedOfferings.Count(o =>
                o.Status == OfferingStatus.OpenForEnrollment
                || o.Status == OfferingStatus.InProgress
                || o.Status == OfferingStatus.Draft
            );

            activeEnrolledAthletesCount =
                await _overviewReadRepository.CountActiveEnrolledAthletesAsync(
                    tenantId,
                    scopedOfferingIds,
                    ct
                );
            pendingTrialsCount = await _overviewReadRepository.CountPendingTrialsAsync(
                tenantId,
                scopedOfferingIds,
                ct
            );
        }
        else
        {
            var tenantOfferings = await _offeringRepository.FindAsync(
                o => o.TenantId == tenantId && !o.IsDeleted,
                ct
            );

            HashSet<Guid>? accessibleBranches = null;
            if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
            {
                var distinctBranches = tenantOfferings.Select(o => o.BranchId).Distinct().ToList();
                accessibleBranches =
                    distinctBranches.Count == 0
                        ? new HashSet<Guid>()
                        : (
                            await _scopeResolver.GetAccessibleBranchIdsAsync(
                                tenantId,
                                distinctBranches,
                                "branches.scope-override",
                                ct
                            )
                        ).ToHashSet();
            }

            var scopedOfferings =
                accessibleBranches != null
                    ? tenantOfferings.Where(o => accessibleBranches.Contains(o.BranchId)).ToList()
                    : tenantOfferings.ToList();
            var scopedOfferingIds = scopedOfferings.Select(o => o.Id).ToHashSet();

            activeOfferingsCount = scopedOfferings.Count(o =>
                o.Status == OfferingStatus.OpenForEnrollment
                || o.Status == OfferingStatus.InProgress
                || o.Status == OfferingStatus.Draft
            );

            var activeEnrollments =
                _enrollmentRepository != null
                    ? (
                        await _enrollmentRepository.FindAsync(
                            e =>
                                e.TenantId == tenantId
                                && !e.IsDeleted
                                && e.Status == EnrollmentStatus.Active,
                            ct
                        )
                    )
                        .Where(e =>
                            accessibleBranches == null || scopedOfferingIds.Contains(e.OfferingId)
                        )
                        .ToList()
                    : new List<AcademyEnrollment>();

            activeEnrolledAthletesCount = activeEnrollments
                .Select(e => e.AthleteId)
                .Distinct()
                .Count();

            pendingTrialsCount =
                _trialRepository != null
                    ? (
                        await _trialRepository.FindAsync(
                            t =>
                                t.TenantId == tenantId
                                && !t.IsDeleted
                                && (
                                    t.Status == TrialStatus.Requested
                                    || t.Status == TrialStatus.Scheduled
                                ),
                            ct
                        )
                    ).Count(t =>
                        accessibleBranches == null || scopedOfferingIds.Contains(t.OfferingId)
                    )
                    : 0;
        }

        int? maxAthletes =
            _featureChecker != null
                ? await _featureChecker.GetLimitAsync(tenantId, "Academy.MaxAthletes", ct)
                : null;
        int? maxPrograms =
            _featureChecker != null
                ? await _featureChecker.GetLimitAsync(tenantId, "Academy.MaxPrograms", ct)
                : null;
        int? maxTrainingGroups =
            _featureChecker != null
                ? await _featureChecker.GetLimitAsync(tenantId, "Academy.MaxTrainingGroups", ct)
                : null;

        var isConfigured = activeOfferingsCount > 0;
        var setupStatus = isConfigured
            ? "Configured"
            : (totalProgramsCount > 0 ? "PartiallyConfigured" : "NotConfigured");

        var statusMessage = setupStatus switch
        {
            "Configured" => "Academy operational. Programs and offerings active.",
            "PartiallyConfigured" => "Programs configured. Seasonal offerings setup required.",
            _ => "Academy capability active. Multi-sport programs and offerings setup required.",
        };

        var encryptedTenantId = _idEncryption != null ? _idEncryption.Encrypt(tenantId) : null;

        var response = new AcademyOverviewResponse(
            IsEnabled: true,
            TenantId: encryptedTenantId,
            MaxAthletes: maxAthletes,
            MaxPrograms: maxPrograms,
            MaxTrainingGroups: maxTrainingGroups,
            ActiveProgramsCount: activeProgramsCount,
            ActiveOfferingsCount: activeOfferingsCount,
            ActiveEnrollmentsCount: activeEnrolledAthletesCount,
            PendingTrialsCount: pendingTrialsCount,
            ConfiguredFeatures: new[]
            {
                "Programs",
                "Offerings",
                "Trials",
                "Enrollments",
                "Groups",
                "Locations",
            },
            StatusMessage: statusMessage,
            SetupStatus: setupStatus,
            IsConfigured: isConfigured,
            ActiveEnrolledAthletesCount: activeEnrolledAthletesCount
        );

        return Result<AcademyOverviewResponse>.Success(response);
    }
}
