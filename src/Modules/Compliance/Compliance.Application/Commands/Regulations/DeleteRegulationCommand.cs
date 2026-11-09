using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for delete regulation command.
/// Contains fields such as Id.
/// </summary>
public sealed record DeleteRegulationCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Regulation:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
