using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for confirm erasure command.
/// Contains fields such as DsrId.
/// </summary>
public sealed record ConfirmErasureCommand(Guid DsrId, Guid AdminId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
