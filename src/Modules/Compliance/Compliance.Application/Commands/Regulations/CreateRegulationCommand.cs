using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command to create regulation.
/// </summary>
public sealed record CreateRegulationCommand(
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
) : ICommand<Guid>;
