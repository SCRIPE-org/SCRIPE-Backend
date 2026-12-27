using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
//  PAYOUT RETRY COMMAND
//  Platform-user operation (OperationalUserOnly) — mirrors ProcessPayoutCommand's conventions.
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Retries settlement for a payout that previously landed on
/// <see cref="Marketplace.Domain.Enums.PayoutStatus.Failed"/> — the "requires manual
/// intervention or retry" state a Failed payout otherwise has no way back from:
/// <see cref="ProcessPayoutCommand"/>'s own guard permanently rejects any non-Pending payout,
/// and the monthly payout batch job's dedup check treats an existing Failed row as
/// "already handled" for that developer/period, so it is never recreated either.
///
/// Re-enters the same concurrency-safe Processing → Paid/Failed transition that
/// <see cref="ProcessPayoutCommand"/> uses (see <see cref="PayoutSettlementExecutor"/>),
/// just starting from Failed instead of Pending.
/// This is a platform-user action — not exposed to developer self-service.
/// </summary>
public sealed record RetryFailedPayoutCommand(
    /// <summary>The unique identifier of the Failed DeveloperPayout to retry.</summary>
    Guid PayoutId,
    /// <summary>Optional external payment reference (bank transfer ID, etc.) for this retry attempt.</summary>
    string? ExternalReference
) : ICommand<bool>, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Marketplace.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- same "appfinancials" fallback key as
    /// <see cref="ProcessPayoutCommand"/> (both are fronted by <c>AppFinancialsController</c>,
    /// which carries no explicit <c>[Resource]</c> attribute); this is this command's own,
    /// distinct <see cref="IHasRestrictableFields"/> implementation for field-level security enforcement.
    /// </summary>
    public string RestrictableResource => "appfinancials";

    /// <summary>
    /// Exposes <see cref="ExternalReference"/> under the domain/read-DTO field name
    /// (<see cref="Marketplace.Domain.Entities.DeveloperPayout.StripeTransferId"/>) so
    /// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>'s
    /// per-property reflection can see this write under the same name a user would configure a
    /// restriction against. Purely additive -- see <see cref="ProcessPayoutCommand.StripeTransferId"/>
    /// for the identical rationale; <see cref="PayoutSettlementExecutor"/>'s own guard is shared but
    /// untouched by either command's marker wiring.
    /// </summary>
    public string? StripeTransferId => ExternalReference;
}
