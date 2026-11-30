using Academy.Application.DTOs;
using Academy.Application.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record ListTrainingSessionsQuery(TrainingSessionFilter Filter)
    : IQuery<Result<TrainingSessionsPage>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record GetTrainingSessionQuery(Guid SessionId)
    : IQuery<Result<TrainingSessionDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record GetTrainingSessionGroupContextQuery(Guid GroupId)
    : IQuery<Result<TrainingSessionGroupContextDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class TrainingSessionQueryHandler(TrainingSessionService sessions)
    : IRequestHandler<ListTrainingSessionsQuery, Result<TrainingSessionsPage>>,
        IRequestHandler<GetTrainingSessionQuery, Result<TrainingSessionDto>>,
        IRequestHandler<GetTrainingSessionGroupContextQuery, Result<TrainingSessionGroupContextDto>>
{
    public Task<Result<TrainingSessionsPage>> Handle(
        ListTrainingSessionsQuery request,
        CancellationToken ct
    ) => sessions.ListAsync(request.Filter, ct);

    public Task<Result<TrainingSessionDto>> Handle(
        GetTrainingSessionQuery request,
        CancellationToken ct
    ) => sessions.GetAsync(request.SessionId, ct);

    public Task<Result<TrainingSessionGroupContextDto>> Handle(
        GetTrainingSessionGroupContextQuery request,
        CancellationToken ct
    ) => sessions.GetGroupContextAsync(request.GroupId, ct);
}
