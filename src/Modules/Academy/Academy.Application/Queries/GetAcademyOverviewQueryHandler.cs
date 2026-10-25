using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.DTOs;

namespace Academy.Application.Queries;

/// <summary>
/// Handler for GetAcademyOverviewQuery.
/// Validates tenant context and returns operational overview without mock records.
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
            MaxAthletes: -1,
            MaxPrograms: -1,
            MaxTrainingGroups: -1,
            ActiveProgramsCount: 0,
            ActiveOfferingsCount: 0,
            ActiveEnrollmentsCount: 0,
            PendingTrialsCount: 0,
            ConfiguredFeatures: new[]
            {
                "Programs",
                "Offerings",
                "Enrollments",
                "Trials",
                "Groups",
                "Sessions",
                "Attendance"
            },
            StatusMessage: "Academy foundation operational. S1 program configuration pending."
        );

        return Task.FromResult(Result<AcademyOverviewResponse>.Success(response));
    }
}
