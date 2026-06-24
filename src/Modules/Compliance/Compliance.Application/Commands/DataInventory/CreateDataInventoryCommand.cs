using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Command to create data inventory.
/// </summary>
public sealed record CreateDataInventoryCommand(
    Guid TenantId,
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : ICommand<Guid>;

