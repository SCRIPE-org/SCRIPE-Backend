using Core.Application.Events;
using Marketplace.Application.Commands;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Commands;

// ═══════════════════════════════════════════════════════════════
//  PAYOUT COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Handles payout processing for a specific <see cref="Marketplace.Domain.Entities.DeveloperPayout"/>.
///
/// Business Rules:
///   - Only Pending payouts can be processed (prevents double-processing). The initial
///     in-memory Status check is followed by a conditional Pending → Processing update
///     guarded by <see cref="Marketplace.Domain.Entities.DeveloperPayout.ConcurrencyStamp"/>:
///     if another request already claimed the payout, the write affects zero rows and EF Core
///     raises a DbUpdateConcurrencyException (matched by type name below, since the Application
///     layer intentionally has no compile-time reference to EF Core), and this handler reports
///     a conflict instead of letting both callers race the payout through to Paid.
///   - Sets status to Processing immediately, then Paid upon completion.
///   - Stores the ExternalReference (bank transfer ID / Stripe transfer ID) for reconciliation.
///   - On failure, transitions to Failed with error details rather than throwing.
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
            return Result.Failure<bool>(Error.Validation($"Payout is not in Pending state (current: {payout.Status})"));

        // Transition: Pending → Processing. ConcurrencyStamp is part of the WHERE clause EF Core
        // generates for this UPDATE, so it only succeeds if the row is still at the stamp value
        // we just read. A second, near-simultaneous caller that read the same Pending row loses
        // this race with DbUpdateConcurrencyException instead of also driving the payout to Paid.
        payout.Status = PayoutStatus.Processing;
        payout.ConcurrencyStamp = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(request.ExternalReference))
            payout.StripeTransferId = request.ExternalReference;

        payoutRepo.Update(payout);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        // Matched by type name (not a catch clause on the concrete EF Core type) because the
        // Application layer must not take a compile-time dependency on Microsoft.EntityFrameworkCore;
        // see TransferAdminCommandHandler for the same convention elsewhere in this codebase.
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            logger.LogInformation(
                "Concurrent payout claim rejected; another request already moved payout {PayoutId} out of Pending.",
                payout.Id);
            return Result.Failure<bool>(Error.Conflict("Payout is already being processed by another request"));
        }

        try
        {
            // In a real implementation this would call Stripe API, then set Paid/Failed.
            // Here we simulate immediate success (extend with background job for real Stripe integration).
            payout.Status = PayoutStatus.Paid;
            payout.ConcurrencyStamp = Guid.NewGuid();
            payoutRepo.Update(payout);
            await uow.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Payout processing failed after being claimed; marking Failed. PayoutId={PayoutId}",
                payout.Id);

            payout.Status = PayoutStatus.Failed;
            payout.ConcurrencyStamp = Guid.NewGuid();
            payoutRepo.Update(payout);
            await uow.SaveChangesAsync(ct);

            return Result.Failure<bool>(Error.Problem($"Payout processing failed: {ex.Message}"));
        }

        await eventPublisher.PublishAsync(new PayoutProcessedEvent(payout.Id, payout.DeveloperProfileId, payout.Amount), ct);

        return Result.Success(true);
    }
}
