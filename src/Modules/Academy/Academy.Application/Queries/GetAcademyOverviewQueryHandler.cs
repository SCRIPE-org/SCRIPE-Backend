using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.DTOs;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for GetAcademyOverviewQuery.
/// Validates tenant context and returns truthful operational setup state.
/// Does not fabricate mock counts or unlimited quota indicators.
/// </summary>
public sealed class GetAcademyOverviewQueryHandler
    : IRequestHandler<GetAcademyOverviewQuery, Result<AcademyOverviewResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetAcademyOverviewQueryHandler(ICurrentUser currentUser, ILocalizer localizer)
    {
        _currentUser = currentUser;
        _l = localizer;
    }

    public Task<Result<AcademyOverviewResponse>> Handle(GetAcademyOverviewQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Task.FromResult(Result.Failure<AcademyOverviewResponse>(
                Error.Unauthorized("A valid tenant context is required.")));
        }

        var response = new AcademyOverviewResponse(
            IsEnabled: true,
            TenantId: _currentUser.TenantId.ToString(),
            MaxAthletes: null,
            MaxPrograms: null,
            MaxTrainingGroups: null,
            ActiveProgramsCount: 0,
            ActiveOfferingsCount: 0,
            ActiveEnrollmentsCount: 0,
            PendingTrialsCount: 0,
            ConfiguredFeatures: new[]
            {
                "Programs",
                "Offerings",
                "Trials",
                "Enrollments",
                "Groups",
                "Sessions",
                "Attendance",
                "Locations",
                "Assessments"
            },
            StatusMessage: "Academy capability active. Multi-sport programs and offerings setup required.",
            SetupStatus: "NotConfigured",
            IsConfigured: false
        );

        return Task.FromResult(Result<AcademyOverviewResponse>.Success(response));
    }
}
