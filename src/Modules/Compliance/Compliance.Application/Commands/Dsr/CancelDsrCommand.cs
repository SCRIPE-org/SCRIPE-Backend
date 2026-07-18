using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for cancel dsr command.
/// Contains fields such as DsrId.
/// </summary>
public sealed record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
