using Academy.Application.DTOs;
using Academy.Application.Services;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Commands;

public sealed record CreateTrainingSessionCommand(TrainingSessionSchedule Schedule)
    : IRequest<Result<TrainingSessionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record RescheduleTrainingSessionCommand(Guid SessionId, TrainingSessionSchedule Schedule)
    : IRequest<Result<TrainingSessionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record TransitionTrainingSessionCommand(
    Guid SessionId, TrainingSessionStatus Target, string? ExpectedVersion, string? Reason)
    : IRequest<Result<TrainingSessionDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class TrainingSessionCommandHandler(TrainingSessionService sessions)
    : IRequestHandler<CreateTrainingSessionCommand, Result<TrainingSessionDto>>,
      IRequestHandler<RescheduleTrainingSessionCommand, Result<TrainingSessionDto>>,
      IRequestHandler<TransitionTrainingSessionCommand, Result<TrainingSessionDto>>
{
    public Task<Result<TrainingSessionDto>> Handle(CreateTrainingSessionCommand request, CancellationToken ct) =>
        sessions.CreateAsync(request.Schedule, ct);

    public Task<Result<TrainingSessionDto>> Handle(RescheduleTrainingSessionCommand request, CancellationToken ct) =>
        sessions.RescheduleAsync(request.SessionId, request.Schedule, ct);

    public Task<Result<TrainingSessionDto>> Handle(TransitionTrainingSessionCommand request, CancellationToken ct) =>
        sessions.TransitionAsync(request.SessionId, request.Target, request.ExpectedVersion, request.Reason, ct);
}
