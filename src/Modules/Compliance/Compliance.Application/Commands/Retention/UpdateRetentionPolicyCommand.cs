using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command payload record used to execute state changes for update retention policy command.
/// Contains fields such as TenantId, PolicyId, RetentionDays, ExpiryAction.
/// </summary>
public sealed record UpdateRetentionPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "complianceretention" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from
    /// <c>ComplianceRetentionController</c>. No live PII/financial candidate exists on this
    /// command (<see cref="RetentionDays"/> and <see cref="ExpiryAction"/> are the only
    /// fields, both weak); <see cref="ExpiryAction"/> is wired as the restrictable field for
    /// consistency with the rest of this resource.
    /// </summary>
    public string RestrictableResource => "complianceretention";
}
