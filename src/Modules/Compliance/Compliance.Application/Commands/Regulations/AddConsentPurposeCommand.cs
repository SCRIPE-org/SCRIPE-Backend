using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command to add consent purpose.
/// </summary>
public sealed record AddConsentPurposeCommand(
    Guid RegulationProfileId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand<Guid>;
