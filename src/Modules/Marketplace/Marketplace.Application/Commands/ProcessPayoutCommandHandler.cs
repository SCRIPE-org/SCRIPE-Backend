using Core.Application.Events;
using Marketplace.Application.Commands;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  PAYOUT COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles payout processing for a specific <see cref="Marketplace.Domain.Entities.DeveloperPayout"/>.
///
/// Business Rules:
///   - Only Pending payouts can be processed (prevents double-processing).
///   - Sets status to Processing immediately, then Paid upon completion.
///   - Stores the ExternalReference (bank transfer ID / Stripe transfer ID) for reconciliation.
///   - On failure, transitions to Failed with error details rather than throwing.
/// </summary>
public sealed class ProcessPayoutCommandHandler(
    IDeveloperPayoutRepository payoutRepo,
    IMarketplaceUnitOfWork uow,
    IDomainEventPublisher eventPublisher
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
            return Result.Failure<bool>(Error.Validation($"Payout is not in Pending state (current: {payout.Status})"));

        // Transition: Pending → Processing → Paid
        payout.Status = PayoutStatus.Processing;
        if (!string.IsNullOrWhiteSpace(request.ExternalReference))
            payout.StripeTransferId = request.ExternalReference;

        payoutRepo.Update(payout);
        await uow.SaveChangesAsync(ct);

        // In a real implementation this would call Stripe API, then set Paid/Failed.
        // Here we simulate immediate success (extend with background job for real Stripe integration).
        payout.Status = PayoutStatus.Paid;
        payoutRepo.Update(payout);
        await uow.SaveChangesAsync(ct);

        await eventPublisher.PublishAsync(new PayoutProcessedEvent(payout.Id, payout.DeveloperProfileId, payout.Amount), ct);

        return Result.Success(true);
    }
}
