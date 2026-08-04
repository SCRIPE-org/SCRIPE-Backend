using Core.Application.Common;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
//  PAYOUT RETRY COMMAND
//  Platform-admin operation (AdminOnly) — mirrors ProcessPayoutCommand's conventions.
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
/// This is a platform-admin action — not exposed to developer self-service.
/// </summary>
public sealed record RetryFailedPayoutCommand(
    /// <summary>The unique identifier of the Failed DeveloperPayout to retry.</summary>
    Guid PayoutId,
    /// <summary>Optional external payment reference (bank transfer ID, etc.) for this retry attempt.</summary>
    string? ExternalReference
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Marketplace.Enabled";
}
