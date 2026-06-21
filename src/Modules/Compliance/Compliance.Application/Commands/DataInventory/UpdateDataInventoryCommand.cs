using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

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
) : ICommand;
