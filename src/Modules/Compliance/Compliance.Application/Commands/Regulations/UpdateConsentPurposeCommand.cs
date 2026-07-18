using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for update consent purpose command.
/// Contains fields such as PurposeId, Key, Name, Description.
/// </summary>
public sealed record UpdateConsentPurposeCommand(
    Guid PurposeId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["ConsentPurpose:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
