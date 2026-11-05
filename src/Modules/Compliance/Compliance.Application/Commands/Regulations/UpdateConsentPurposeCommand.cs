using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for update consent purpose command.
/// Contains fields such as PurposeId, Key, Name, Description.
/// </summary>
public sealed record UpdateConsentPurposeCommand(
    Guid PurposeId,
    string Key,
    string Name,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["ConsentPurpose:"];
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "complianceregulations" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>ComplianceRegulationsController</c> (shared with <c>UpdateRegulationCommand</c> --
    /// same controller, no <c>[Resource]</c> override, so a restriction on this key affects
    /// both writes). Known limitation: <see cref="Description"/> is unconditionally assigned by
    /// the handler (no <c>!= null</c> guard), so omitting it clears it rather than leaving it
    /// untouched -- same accepted trade-off already shipped on <c>UpdateAdminCommandHandler</c>
    /// and Waves 1-2.
    /// </summary>
    public string RestrictableResource => "complianceregulations";
}
