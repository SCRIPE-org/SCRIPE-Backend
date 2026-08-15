using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for update regulation command.
/// Contains fields such as Id, Code, Name, Jurisdiction.
/// </summary>
public sealed record UpdateRegulationCommand(
    Guid Id,
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Regulation:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
