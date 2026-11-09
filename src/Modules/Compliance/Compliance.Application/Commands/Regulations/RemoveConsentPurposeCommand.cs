using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for remove consent purpose command.
/// Contains fields such as PurposeId.
/// </summary>
public sealed record RemoveConsentPurposeCommand(Guid PurposeId)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}
