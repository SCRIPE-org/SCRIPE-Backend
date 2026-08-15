using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for add consent purpose command.
/// Contains fields such as RegulationProfileId, Key, Name, Description.
/// </summary>
public sealed record AddConsentPurposeCommand(
    Guid RegulationProfileId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
