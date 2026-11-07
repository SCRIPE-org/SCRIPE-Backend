using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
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
    bool IsErasable,
    bool IsExportable,
    string LegalBasis
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["DataInventory:"];
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "compliancedatainventory" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>ComplianceDataInventoryController</c>. Known limitation: <see cref="Description"/> is
    /// unconditionally assigned by the handler (no <c>!= null</c> guard), so omitting it clears
    /// it rather than leaving it untouched -- same accepted trade-off already shipped on
    /// <c>UpdateAdminCommandHandler</c> and Waves 1-2.
    /// </summary>
    public string RestrictableResource => "compliancedatainventory";
}
