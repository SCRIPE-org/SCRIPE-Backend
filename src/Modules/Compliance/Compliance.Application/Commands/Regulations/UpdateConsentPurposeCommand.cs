using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Regulations;

public record UpdateConsentPurposeCommand(
    Guid PurposeId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand;
