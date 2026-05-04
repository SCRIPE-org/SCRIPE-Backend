using Core.Application.Abstractions;

namespace Compliance.Application.Commands.DataInventory;

public record CreateDataInventoryCommand(
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string Sensitivity,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : ICommand<Guid>;
