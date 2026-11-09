using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for cancel dsr command.
/// Contains fields such as DsrId.
/// </summary>
public sealed record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}
