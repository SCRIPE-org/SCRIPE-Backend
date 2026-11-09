using AstraFlow.Mediator;
using Core.Application.Events;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Commands;

/// <summary>
/// Handles retry of a Failed <see cref="Marketplace.Domain.Entities.DeveloperPayout"/>.
///
/// This is the real retry/reconciliation path a Failed payout previously had no way back
/// from: repo-wide, only <see cref="ProcessPayoutCommandHandler"/> ever assigned
/// <see cref="PayoutStatus.Failed"/> or <see cref="PayoutStatus.Processing"/>, its own guard
/// permanently rejected any non-Pending payout, and the monthly payout batch job's dedup check
/// treats any existing row for a developer/period — regardless of status — as "already
/// handled," so it never re-created one either. This handler gives an admin (or a future
/// scheduled job) an explicit, auditable way to re-attempt settlement for a Failed payout.
///
/// Reuses <see cref="PayoutSettlementExecutor"/> — the exact same concurrency-safe
/// claim/settle mechanism <see cref="ProcessPayoutCommandHandler"/> uses — so a retry goes
/// through identical protections (EF <c>ConcurrencyStamp</c> guard against a second concurrent
/// claim of the same payout, Paid/Failed outcome handling, including the Failed-persist
/// exception safety fix). The only difference from a fresh process request is the starting
/// status this handler accepts: Failed instead of Pending.
/// </summary>
public sealed class RetryFailedPayoutCommandHandler(
    IDeveloperPayoutRepository payoutRepo,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher,
    ILogger<RetryFailedPayoutCommandHandler> logger
) : IRequestHandler<RetryFailedPayoutCommand, Result<bool>>
{
    /// <summary>
    /// Validates the payout exists and is in Failed state, then re-claims it (Processing)
    /// and re-attempts settlement (Paid), via the same path <see cref="ProcessPayoutCommandHandler"/> uses.
    /// </summary>
    public async Task<Result<bool>> Handle(RetryFailedPayoutCommand request, CancellationToken ct)
    {
        var payout = await payoutRepo.GetByIdAsync(request.PayoutId, ct);
        if (payout is null)
            return Result.Failure<bool>(Error.NotFound($"Payout {request.PayoutId} not found"));

        if (payout.Status != PayoutStatus.Failed)
        {
            return Result.Failure<bool>(
                Error.Validation($"Only Failed payouts can be retried (current: {payout.Status}).")
            );
        }

        logger.LogInformation("Retrying previously-Failed payout {PayoutId}.", payout.Id);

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
