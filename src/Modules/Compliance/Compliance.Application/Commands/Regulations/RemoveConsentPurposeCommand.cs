using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for remove consent purpose command.
/// Contains fields such as PurposeId.
/// </summary>
public sealed record RemoveConsentPurposeCommand(Guid PurposeId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
