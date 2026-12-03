using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

public sealed record CreateShiftTemplateCommand(
    string Code,
    string Name,
    string? Description,
    string StartTime,
    string EndTime,
    int BreakMinutes,
    int GraceLateMinutes = 15,
    int GraceEarlyDepartureMinutes = 15
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftTemplates:"];
}

public sealed record UpdateShiftTemplateCommand(
    string Id,
    string Name,
    string? Description,
    string StartTime,
    string EndTime,
    int BreakMinutes,
    int GraceLateMinutes,
    int GraceEarlyDepartureMinutes,
    bool IsActive = true
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftTemplates:"];
}

public sealed record DeleteShiftTemplateCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["ShiftTemplates:"];
}
