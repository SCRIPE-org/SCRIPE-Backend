using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands;

public sealed record CreateWorkScheduleCommand(
    string Code,
    string Name,
    string? Description,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    List<WorkScheduleDayDto> Days
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkSchedules:"];
}

public sealed record UpdateWorkScheduleCommand(
    string Id,
    string Name,
    string? Description,
    bool IsActive,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    List<WorkScheduleDayDto> Days
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkSchedules:"];
}

public sealed record DeleteWorkScheduleCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["WorkSchedules:"];
}
