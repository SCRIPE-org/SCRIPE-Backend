using Academy.Application.DTOs;
using Academy.Application.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Commands;

/// <summary>Records new marks and the durable receipt for this bulk request.</summary>
public sealed record RecordSessionAttendanceCommand(Guid SessionId, BulkAttendanceRequest Request)
    : ICommand<BulkAttendanceResponse>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

/// <summary>Corrects a saved mark and appends the committed before/after audit.</summary>
public sealed record CorrectSessionAttendanceCommand(Guid SessionId, Guid AthleteId, CorrectAttendanceRequest Request)
    : ICommand<AttendanceRecord>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class RecordSessionAttendanceCommandHandler(SessionAttendanceService service)
    : IRequestHandler<RecordSessionAttendanceCommand, Result<BulkAttendanceResponse>>
{
    public Task<Result<BulkAttendanceResponse>> Handle(RecordSessionAttendanceCommand command, CancellationToken ct) =>
        service.RecordAsync(command.SessionId, command.Request, ct);
}

public sealed class CorrectSessionAttendanceCommandHandler(SessionAttendanceService service)
    : IRequestHandler<CorrectSessionAttendanceCommand, Result<AttendanceRecord>>
{
    public Task<Result<AttendanceRecord>> Handle(CorrectSessionAttendanceCommand command, CancellationToken ct) =>
        service.CorrectAsync(command.SessionId, command.AthleteId, command.Request, ct);
}
