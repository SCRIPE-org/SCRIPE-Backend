using AstraFlow.Mediator;
using Core.Application.Events;
using Marketplace.Application.Commands;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  PAYOUT COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles payout processing for a specific <see cref="Marketplace.Domain.Entities.DeveloperPayout"/>.
///
/// Business Rules:
///   - Only Pending payouts can be processed here (prevents double-processing). The initial
///     in-memory Status check is followed by a conditional Pending → Processing update
///     guarded by <see cref="Marketplace.Domain.Entities.DeveloperPayout.ConcurrencyStamp"/>:
///     if another request already claimed the payout, the write affects zero rows and EF Core
///     raises a DbUpdateConcurrencyException (matched by type name, since the Application layer
///     intentionally has no compile-time reference to EF Core), and this handler reports a
///     conflict instead of letting both callers race the payout through to Paid. See
///     <see cref="PayoutSettlementExecutor"/> for the shared claim/settle mechanism.
///   - Sets status to Processing immediately, then Paid upon completion.
///   - Stores the ExternalReference (bank transfer ID / Stripe transfer ID) for reconciliation.
///   - On failure, transitions to Failed with error details rather than throwing.
///   - A payout that lands on Failed is NOT retryable through this command — use
///     <see cref="RetryFailedPayoutCommand"/>, which re-enters the same concurrency-safe
///     claim/settle path starting from Failed instead of Pending.
/// </summary>
public sealed class ProcessPayoutCommandHandler(
    IDeveloperPayoutRepository payoutRepo,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher,
    ILogger<ProcessPayoutCommandHandler> logger
) : IRequestHandler<ProcessPayoutCommand, Result<bool>>
{
    /// <summary>
    /// Validates the payout exists and is in Pending state, then transitions it
    /// to Processing and finally Paid, recording the external reference.
    /// </summary>
    public async Task<Result<bool>> Handle(ProcessPayoutCommand request, CancellationToken ct)
    {
        var payout = await payoutRepo.GetByIdAsync(request.PayoutId, ct);
        if (payout is null)
            return Result.Failure<bool>(Error.NotFound($"Payout {request.PayoutId} not found"));

        if (payout.Status != PayoutStatus.Pending)
        {
            var hint =
                payout.Status == PayoutStatus.Failed
                    ? " Failed payouts can be retried via the retry payout action."
                    : string.Empty;
            return Result.Failure<bool>(
                Error.Validation(
                    $"Payout is not in Pending state (current: {payout.Status}).{hint}"
                )
            );
        }

        return await PayoutSettlementExecutor.ClaimAndSettleAsync(
            payout,
            request.ExternalReference,
            payoutRepo,
            uow,
            eventPublisher,
            logger,
            ct
        );
    }
}
