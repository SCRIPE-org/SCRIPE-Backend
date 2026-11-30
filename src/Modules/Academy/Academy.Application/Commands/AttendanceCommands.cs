using Academy.Application.DTOs;
using Academy.Application.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Academy.Application.Commands;

/// <summary>Records new marks for a training session via pipeline 3-TX idempotency.</summary>
public sealed record RecordSessionAttendanceCommand(Guid SessionId, BulkAttendanceRequest Request)
    : ICommand<BulkAttendanceResponse>,
        IRequireFeature,
        IIdempotentCommand,
        IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-attendance";
}

/// <summary>Corrects a saved mark and appends the committed before/after audit.</summary>
public sealed record CorrectSessionAttendanceCommand(
    Guid SessionId,
    Guid AthleteId,
    CorrectAttendanceRequest Request
) : ICommand<AttendanceRecord>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-attendance";
}

public sealed class RecordSessionAttendanceCommandHandler(
    SessionAttendanceService service,
    ICurrentUser currentUser,
    IRestrictedFieldsResolver restrictedFieldsResolver,
    ILocalizer localizer
) : IRequestHandler<RecordSessionAttendanceCommand, Result<BulkAttendanceResponse>>
{
    public async Task<Result<BulkAttendanceResponse>> Handle(
        RecordSessionAttendanceCommand command,
        CancellationToken ct
    )
    {
        var flsError = await AttendanceWriteRestrictionGuard.ValidateAsync(
            currentUser,
            restrictedFieldsResolver,
            localizer,
            command.RestrictableResource,
            command.Request,
            command.Request.Entries,
            ct
        );
        if (flsError is not null)
        {
            return Result.Failure<BulkAttendanceResponse>(flsError);
        }

        return await service.RecordAsync(command.SessionId, command.Request, ct);
    }
}

public sealed class CorrectSessionAttendanceCommandHandler(
    SessionAttendanceService service,
    ICurrentUser currentUser,
    IRestrictedFieldsResolver restrictedFieldsResolver,
    ILocalizer localizer
) : IRequestHandler<CorrectSessionAttendanceCommand, Result<AttendanceRecord>>
{
    public async Task<Result<AttendanceRecord>> Handle(
        CorrectSessionAttendanceCommand command,
        CancellationToken ct
    )
    {
        var flsError = await AttendanceWriteRestrictionGuard.ValidateAsync(
            currentUser,
            restrictedFieldsResolver,
            localizer,
            command.RestrictableResource,
            command.Request,
            entries: null,
            ct
        );
        if (flsError is not null)
        {
            return Result.Failure<AttendanceRecord>(flsError);
        }

        return await service.CorrectAsync(
            command.SessionId,
            command.AthleteId,
            command.Request,
            ct
        );
    }
}

internal static class AttendanceWriteRestrictionGuard
{
    public static async Task<Error?> ValidateAsync(
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ILocalizer localizer,
        string resource,
        object payload,
        IEnumerable<AttendanceEntry?>? entries,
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
        if (restrictedFields.Count == 0)
        {
            return null;
        }

        if (
            FieldRestrictionWriteValidator.HasRestrictedWriteViolation(payload, restrictedFields)
            || (
                entries is not null
                && entries.Any(e =>
                    e is not null
                    && FieldRestrictionWriteValidator.HasRestrictedWriteViolation(
                        e,
                        restrictedFields
                    )
                )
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
