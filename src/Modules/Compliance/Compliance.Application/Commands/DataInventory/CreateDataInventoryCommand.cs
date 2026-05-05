using Core.Application.Abstractions;

namespace Compliance.Application.Commands.DataInventory;

public record CreateDataInventoryCommand(
    Guid TenantId,
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    string Sensitivity,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : ICommand<Guid>;

