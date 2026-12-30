using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for cancel dsr command.
/// Contains fields such as DsrId.
/// </summary>
public sealed record CancelDsrCommand(
    Guid DsrId,
    Guid CancelledByUserId,
    [property: RestrictableFieldAlias("Notes")] string? Reason
) : ICommand, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "compliance_dsr";
    public string RequiredFeatureName => "Compliance.Enabled";
}
