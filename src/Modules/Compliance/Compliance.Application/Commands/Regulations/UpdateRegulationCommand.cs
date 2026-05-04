using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Regulations;

public record UpdateRegulationCommand(
    Guid Id,
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
) : ICommand;
