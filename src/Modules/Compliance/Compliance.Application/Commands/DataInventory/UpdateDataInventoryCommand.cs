using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Command payload record used to execute state changes for update data inventory command.
/// Contains fields such as Id, ModuleName, EntityName, FieldName.
/// </summary>
public sealed record UpdateDataInventoryCommand(
    Guid Id,
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["DataInventory:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
