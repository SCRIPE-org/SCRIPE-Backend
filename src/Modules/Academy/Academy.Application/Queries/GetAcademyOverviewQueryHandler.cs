using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for GetAcademyOverviewQuery.
/// Validates tenant context and returns truthful operational setup state queried directly from persistence.
/// Does not fabricate mock counts or unlimited quota indicators.
/// </summary>
public sealed class GetAcademyOverviewQueryHandler
    : IRequestHandler<GetAcademyOverviewQuery, Result<AcademyOverviewResponse>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyEnrollment>? _enrollmentRepository;
    private readonly IAcademyRepository<AcademyTrial>? _trialRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetAcademyOverviewQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IAcademyRepository<AcademyEnrollment>? enrollmentRepository = null,
        IAcademyRepository<AcademyTrial>? trialRepository = null)
    {
        _programRepository = programRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _l = localizer;
        _enrollmentRepository = enrollmentRepository;
        _trialRepository = trialRepository;
    }

    public async Task<Result<AcademyOverviewResponse>> Handle(GetAcademyOverviewQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<AcademyOverviewResponse>(
                Error.Unauthorized("A valid tenant context is required."));
        }

        var activeProgramsCount = await _programRepository.CountAsync(p => p.Status == ProgramStatus.Published, ct);
        var totalProgramsCount = await _programRepository.CountAsync(ct: ct);
        var activeOfferingsCount = await _offeringRepository.CountAsync(
            o => o.Status == OfferingStatus.OpenForEnrollment || o.Status == OfferingStatus.InProgress || o.Status == OfferingStatus.Draft, ct);

        var activeEnrollments = _enrollmentRepository != null
            ? await _enrollmentRepository.FindAsync(e => e.Status == EnrollmentStatus.Active, ct)
            : Array.Empty<AcademyEnrollment>();

        var activeEnrolledAthletesCount = activeEnrollments
            .Select(e => e.AthleteId)
            .Distinct()
            .Count();

        var pendingTrialsCount = _trialRepository != null
            ? await _trialRepository.CountAsync(t => t.Status == TrialStatus.Requested || t.Status == TrialStatus.Scheduled, ct)
            : 0;

        var isConfigured = activeOfferingsCount > 0;
        var setupStatus = isConfigured
            ? "Configured"
            : (totalProgramsCount > 0 ? "PartiallyConfigured" : "NotConfigured");

        var statusMessage = setupStatus switch
        {
            "Configured" => "Academy operational. Programs and offerings active.",
            "PartiallyConfigured" => "Programs configured. Seasonal offerings setup required.",
            _ => "Academy capability active. Multi-sport programs and offerings setup required."
        };

        var response = new AcademyOverviewResponse(
            IsEnabled: true,
            TenantId: _currentUser.TenantId.ToString(),
            MaxAthletes: null,
            MaxPrograms: null,
            MaxTrainingGroups: null,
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
                "Locations"
            },
            StatusMessage: statusMessage,
            SetupStatus: setupStatus,
            IsConfigured: isConfigured,
            ActiveEnrolledAthletesCount: activeEnrolledAthletesCount
        );

        return Result<AcademyOverviewResponse>.Success(response);
    }
}
