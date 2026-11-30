using Academy.Application.DTOs;
using Academy.Application.Services;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Academy.Application.Commands;

public sealed record CreateTrainingSessionCommand(TrainingSessionSchedule Schedule)
    : ICommand<TrainingSessionDto>,
        IRequireFeature,
        IIdempotentCommand,
        IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-sessions";
}

public sealed record RescheduleTrainingSessionCommand(
    Guid SessionId,
    TrainingSessionSchedule Schedule
) : ICommand<TrainingSessionDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-sessions";
}

public sealed record TransitionTrainingSessionCommand(
    Guid SessionId,
    TrainingSessionStatus Target,
    string? ExpectedVersion,
    string? Reason
) : ICommand<TrainingSessionDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class TrainingSessionCommandHandler(
    TrainingSessionService sessions,
    ICurrentUser currentUser,
    IRestrictedFieldsResolver restrictedFieldsResolver,
    ILocalizer localizer
)
    : IRequestHandler<CreateTrainingSessionCommand, Result<TrainingSessionDto>>,
        IRequestHandler<RescheduleTrainingSessionCommand, Result<TrainingSessionDto>>,
        IRequestHandler<TransitionTrainingSessionCommand, Result<TrainingSessionDto>>
{
    public async Task<Result<TrainingSessionDto>> Handle(
        CreateTrainingSessionCommand request,
        CancellationToken ct
    )
    {
        var flsError = await ValidateScheduleRestrictionsAsync(
            request.RestrictableResource,
            request.Schedule,
            ct
        );
        if (flsError is not null)
        {
            return Result.Failure<TrainingSessionDto>(flsError);
        }

        return await sessions.CreateAsync(request.Schedule, ct);
    }

    public async Task<Result<TrainingSessionDto>> Handle(
        RescheduleTrainingSessionCommand request,
        CancellationToken ct
    )
    {
        var flsError = await ValidateScheduleRestrictionsAsync(
            request.RestrictableResource,
            request.Schedule,
            ct
        );
        if (flsError is not null)
        {
            return Result.Failure<TrainingSessionDto>(flsError);
        }

        return await sessions.RescheduleAsync(request.SessionId, request.Schedule, ct);
    }

    public Task<Result<TrainingSessionDto>> Handle(
        TransitionTrainingSessionCommand request,
        CancellationToken ct
    ) =>
        sessions.TransitionAsync(
            request.SessionId,
            request.Target,
            request.ExpectedVersion,
            request.Reason,
            ct
        );

    private async Task<Error?> ValidateScheduleRestrictionsAsync(
        string resource,
        TrainingSessionSchedule schedule,
        CancellationToken ct
    )
    {
        if (currentUser.IsSystemProtectedAdmin)
        {
            return null;
        }

        var restrictedFields = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            resource,
            ct
        );
        if (
            restrictedFields.Count > 0
            && FieldRestrictionWriteValidator.HasRestrictedWriteViolation(
                schedule,
                restrictedFields
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.FieldRestricted,
                localizer["field.restrictedWrite", new { resource }]
            );
        }

        return null;
    }
}
