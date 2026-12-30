using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Command payload record used to execute state changes for create data inventory command.
/// Contains fields such as TenantId, ModuleName, EntityName, FieldName.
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
) : ICommand<Guid>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <inheritdoc />
    public string RestrictableResource => "compliance_data_inventory";
}
