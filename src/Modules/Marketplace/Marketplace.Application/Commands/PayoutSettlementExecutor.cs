using Core.Application.Events;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Events;
using Marketplace.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Commands;

/// <summary>
/// Shared execution core for the "claim a payout and drive it through settlement" state
/// machine: &lt;current status&gt; → Processing → Paid, with a Failed fallback on error.
///
/// Used by both <see cref="ProcessPayoutCommandHandler"/> (starts from Pending) and
/// <see cref="RetryFailedPayoutCommandHandler"/> (starts from Failed) so the concurrency-safe
/// claim mechanism and the Paid/Failed transition logic have exactly one implementation —
/// the two callers only differ in which starting <see cref="PayoutStatus"/> they consider
/// valid and the validation message they return when it doesn't match.
/// </summary>
internal static class PayoutSettlementExecutor
{
    /// <summary>
    /// Claims <paramref name="payout"/> (→ Processing), attempts settlement (→ Paid), and
    /// falls back to Failed on error.
    ///
    /// The claim is guarded by <see cref="DeveloperPayout.ConcurrencyStamp"/> — a real EF Core
    /// concurrency token (see <c>DeveloperPayoutConfiguration</c>) that is part of the WHERE
    /// clause EF Core generates for this UPDATE, so it only succeeds if the row is still at the
    /// stamp value the caller just read. A second, near-simultaneous caller that read the same
    /// row (e.g. two admins retrying/processing at once) loses the race with an exception
    /// surfaced by EF Core as DbUpdateConcurrencyException instead of also driving the payout
    /// through to Paid.
    /// </summary>
    public static async Task<Result<bool>> ClaimAndSettleAsync(
        DeveloperPayout payout,
        string? externalReference,
        IDeveloperPayoutRepository payoutRepo,
        IMarketplaceUnitOfWork uow,
        IDomainEventPublisher eventPublisher,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Transition: <current> → Processing.
        payout.Status = PayoutStatus.Processing;
        payout.ConcurrencyStamp = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(externalReference))
            payout.StripeTransferId = externalReference;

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
                "Concurrent payout claim rejected; another request already moved payout {PayoutId} out of its claimable state.",
                payout.Id
            );
            return Result.Failure<bool>(
                Error.Conflict("Payout is already being processed by another request")
            );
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
            logger.LogError(
                ex,
                "Payout processing failed after being claimed; marking Failed. PayoutId={PayoutId}",
                payout.Id
            );

            payout.Status = PayoutStatus.Failed;
            payout.ConcurrencyStamp = Guid.NewGuid();
            payoutRepo.Update(payout);

            try
            {
                await uow.SaveChangesAsync(ct);
            }
            catch (Exception persistEx)
            {
                // Double fault: settlement failed AND the fallback Failed-status persist itself
                // failed. The row is still DB-committed at Processing. Do not let this propagate
                // as an unhandled exception -- that would silently strand the payout at
                // Processing with no recorded reason, reproducing the exact bug this module's
                // Pending/Failed handling was meant to close. Surface it as a loud, actionable
                // failure instead so it is logged and returned, never swallowed.
                logger.LogCritical(
                    persistEx,
                    "Payout {PayoutId} failed settlement AND the fallback Failed-status persist itself "
                        + "failed. The row is still DB-committed at Processing and requires manual reconciliation.",
                    payout.Id
                );
                return Result.Failure<bool>(
                    Error.Problem(
                        $"Payout processing failed and the failure could not be recorded ({persistEx.Message}). "
                            + "Manual reconciliation required."
                    )
                );
            }

            return Result.Failure<bool>(Error.Problem($"Payout processing failed: {ex.Message}"));
        }

        await eventPublisher.PublishAsync(
            new PayoutProcessedEvent(payout.Id, payout.DeveloperProfileId, payout.Amount),
            ct
        );

        return Result.Success(true);
    }
}
