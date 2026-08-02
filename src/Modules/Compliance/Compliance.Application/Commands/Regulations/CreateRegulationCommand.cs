using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for create regulation command.
/// Contains fields such as Code, Name, Jurisdiction, DsrDeadlineDays.
/// </summary>
public sealed record CreateRegulationCommand(
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
