using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command payload record used to execute state changes for update regulation command.
/// Contains fields such as Id, Code, Name, Jurisdiction.
/// </summary>
public sealed record UpdateRegulationCommand(
    Guid Id,
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? DefaultRetentionJson,
    string? ReferenceUrl,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Regulation:"];
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "complianceregulations" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>ComplianceRegulationsController</c> (shared with <c>UpdateConsentPurposeCommand</c> --
    /// same controller, no <c>[Resource]</c> override, so a restriction on this key affects
    /// both writes). No live PII/financial candidate exists on this command; <see cref="Name"/>
    /// is wired as the restrictable field for consistency with the rest of this resource.
    /// </summary>
    public string RestrictableResource => "complianceregulations";
}
