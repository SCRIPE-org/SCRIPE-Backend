using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

public record CreateDataInventoryCommand(
    Guid TenantId,
    string ModuleName,
    string EntityName,
    string FieldName,
    string Category,
    string? Description,
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : IRequest<Result<Guid>>;

