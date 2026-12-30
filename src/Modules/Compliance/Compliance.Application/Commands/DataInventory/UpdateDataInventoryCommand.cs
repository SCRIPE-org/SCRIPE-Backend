using System.Text.Json.Serialization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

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
    [property: DeferRestrictedWriteCheckToHandler] bool? IsErasable,
    [property: DeferRestrictedWriteCheckToHandler] bool? IsExportable,
    string LegalBasis
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    // Keep complete updates compatible with receipts written before omission was tracked.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DescriptionOmitted { get; init; }

    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["DataInventory:"];
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <inheritdoc />
    public string RestrictableResource => "compliance_data_inventory";
}
