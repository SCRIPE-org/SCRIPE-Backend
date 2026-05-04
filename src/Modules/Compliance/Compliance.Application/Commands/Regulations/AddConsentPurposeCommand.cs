using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Regulations;

public record AddConsentPurposeCommand(
    Guid RegulationProfileId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand<Guid>;
