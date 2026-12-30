using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for review dsr command.
/// Contains fields such as DsrId, IsApproved, ReviewingUserId, Resolution.
/// </summary>
public sealed record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingUserId,
    string? Resolution
) : ICommand, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>Use the same resource as the DSR endpoint and permission provider.</summary>
    public string RestrictableResource => "compliance_dsr";
}
