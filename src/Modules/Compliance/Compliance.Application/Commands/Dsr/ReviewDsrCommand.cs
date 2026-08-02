using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for review dsr command.
/// Contains fields such as DsrId, IsApproved, ReviewingAdminId, Resolution.
/// </summary>
public sealed record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
