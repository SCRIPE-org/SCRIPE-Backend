using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
//  PAYOUT COMMANDS
//  All payout commands are platform-user operations (OperationalUserOnly).
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Triggers payout processing for a specific developer payout record.
/// Transitions the payout from Pending → Processing → Completed.
/// This is a platform-user action — not exposed to developer self-service.
/// </summary>
public sealed record ProcessPayoutCommand(
    /// <summary>The unique identifier of the DeveloperPayout to process.</summary>
    Guid PayoutId,
    /// <summary>Optional external payment reference (bank transfer ID, etc.).</summary>
    string? ExternalReference
) : ICommand<bool>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Marketplace.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "appfinancials" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>AppFinancialsController</c>
    /// (lowercased controller name minus the "Controller" suffix; the controller carries no
    /// explicit <c>[Resource]</c> attribute). Shared with <see cref="RetryFailedPayoutCommand"/>
    /// and <c>UpdateMarketplaceCommissionRateCommand</c> -- a restriction configured on this key
    /// affects all three for field-level security enforcement.
    /// </summary>
    public string RestrictableResource => "appfinancials";

    /// <summary>
    /// Exposes <see cref="ExternalReference"/> under the domain/read-DTO field name
    /// (<see cref="Marketplace.Domain.Entities.DeveloperPayout.StripeTransferId"/>, also the name
    /// used by <c>DeveloperPayoutDto</c>) so
    /// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>'s
    /// per-property reflection -- which matches purely by property name against the resolved
    /// resource's restricted-field set -- can see this write under the same name a user would
    /// configure a restriction against. Purely additive: the wire-level parameter/property name
    /// (<see cref="ExternalReference"/>) is unchanged, and <see cref="PayoutSettlementExecutor"/>'s
    /// own <c>!string.IsNullOrWhiteSpace(externalReference)</c> guard (already patch-safe, already
    /// closes the "" gap) is untouched.
    /// </summary>
    public string? StripeTransferId => ExternalReference;
}
