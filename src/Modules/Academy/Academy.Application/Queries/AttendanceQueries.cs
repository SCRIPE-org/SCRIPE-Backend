using Academy.Application.DTOs;
using Academy.Application.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record ListAttendanceSessionsQuery(TrainingSessionFilter Filter)
    : IQuery<Result<TrainingSessionsPage>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record GetAttendanceRegisterQuery(Guid SessionId)
    : IQuery<Result<AttendanceRegister>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record GetAttendanceHistoryQuery(Guid SessionId, Guid AthleteId)
    : IQuery<Result<IReadOnlyList<AttendanceHistoryEntry>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class ListAttendanceSessionsQueryHandler(SessionAttendanceService service)
    : IRequestHandler<ListAttendanceSessionsQuery, Result<TrainingSessionsPage>>
{
    public Task<Result<TrainingSessionsPage>> Handle(
        ListAttendanceSessionsQuery query,
        CancellationToken ct
    ) => service.ListAsync(query.Filter, ct);
}

public sealed class GetAttendanceRegisterQueryHandler(SessionAttendanceService service)
    : IRequestHandler<GetAttendanceRegisterQuery, Result<AttendanceRegister>>
{
    public Task<Result<AttendanceRegister>> Handle(
        GetAttendanceRegisterQuery query,
        CancellationToken ct
    ) => service.GetAsync(query.SessionId, ct);
}

public sealed class GetAttendanceHistoryQueryHandler(SessionAttendanceService service)
    : IRequestHandler<GetAttendanceHistoryQuery, Result<IReadOnlyList<AttendanceHistoryEntry>>>
{
    public Task<Result<IReadOnlyList<AttendanceHistoryEntry>>> Handle(
        GetAttendanceHistoryQuery query,
        CancellationToken ct
    ) => service.HistoryAsync(query.SessionId, query.AthleteId, ct);
}
