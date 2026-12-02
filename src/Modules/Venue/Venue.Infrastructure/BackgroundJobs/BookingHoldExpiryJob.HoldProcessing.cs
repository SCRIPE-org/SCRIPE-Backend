using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>Per-hold CAS expiration processing partial implementation of <see cref="BookingHoldExpiryJob"/>.</summary>
public partial class BookingHoldExpiryJob
{
    /// <summary>
    /// Executes the compare-and-set expiry transaction for a single elapsed hold and releases quota best-effort.
    /// </summary>
    private async Task<ExpiryOutcome> TryExpireHoldAsync(
        Guid tenantId,
        BookingHold hold,
        CancellationToken ct
    )
    {
        Result<ExpiryOutcome> txResult;
        try
        {
            txResult = await unitOfWork.ExecuteInTransactionAsync(
                async txCt =>
                {
                    // D-24: CAS on the hold's own status first. This is the linearization point — whichever
                    // actor (Confirm, an explicit release, or this job) wins it is the one allowed to act on
                    // the allocation it protects. 0 rows means someone else already won; take no action.
                    var holdRows = await bookingHoldRepository.TryExpireAsync(
                        tenantId,
                        hold.Id,
                        txCt
                    );
                    if (holdRows == 0)
                    {
                        logger.LogDebug(
                            "BookingHoldExpiryJob: hold {HoldId} already resolved concurrently — skipped.",
                            hold.Id
                        );
                        return Result.Failure<ExpiryOutcome>(
                            Error.Conflict("AlreadyResolved", "Hold already resolved concurrently")
                        );
                    }

                    // The hold's own HoldCreated ledger entries are the authoritative record of exactly
                    // which (ResourceId, BucketStartUtc, DeltaQuantity) triples it acquired — reverse each
                    // one rather than re-deriving buckets from the reservation interval.
                    var creationEntries =
                        await ledgerRepository.GetByBookingHoldIdIgnoreFiltersAsync(
                            tenantId,
                            hold.Id,
                            txCt
                        );

                    // D-24 deterministic lock order: ascending ResourceId then BucketStartUtc, matching the
                    // acquire-side order so a release can never deadlock against a concurrent acquire.
                    var orderedEntries = creationEntries
                        .OrderBy(e => e.ResourceId)
                        .ThenBy(e => e.BucketStartUtc)
                        .ToList();

                    var releasedDeltas = new List<CapacityLedgerEntry>(orderedEntries.Count);

                    foreach (var entry in orderedEntries)
                    {
                        var bucket = await bucketRepository.GetExistingIgnoreFiltersAsync(
                            tenantId,
                            entry.ResourceId,
                            entry.BucketStartUtc,
                            txCt
                        );
                        if (bucket is null)
                        {
                            // Genuine data anomaly: a HoldCreated entry names a bucket that no longer
                            // exists. Buckets are never deleted (ResourceCapacityBucket's own doc comment),
                            // so this should never happen. Fail loudly rather than silently under-releasing
                            // — corrupting the ledger's arithmetic invariant is worse than a stuck hold.
                            logger.LogError(
                                "BookingHoldExpiryJob: hold {HoldId} references bucket (resource {ResourceId}, bucket {BucketStartUtc}) "
                                    + "that no longer exists — aborting this hold's release, will retry next run.",
                                hold.Id,
                                entry.ResourceId,
                                entry.BucketStartUtc
                            );
                            return Result.Failure<ExpiryOutcome>(
                                Error.Problem(
                                    "Anomaly",
                                    "Referenced capacity bucket does not exist"
                                )
                            );
                        }

                        var newQuantity = bucket.ConsumedQuantity - entry.DeltaQuantity;
                        var bucketRows = await bucketRepository.TryApplyDeltaIgnoreFiltersAsync(
                            tenantId,
                            entry.ResourceId,
                            entry.BucketStartUtc,
                            newQuantity,
                            bucket.Version,
                            txCt
                        );
                        if (bucketRows == 0)
                        {
                            // D-24: stale version. Per the decision register this means "the job takes no
                            // action" — never retried here (unlike CreateHoldCommandHandler's acquire-side
                            // CAS loop). Abandon this hold's whole release; the next scheduled run re-reads
                            // fresh and tries again.
                            logger.LogDebug(
                                "BookingHoldExpiryJob: hold {HoldId} bucket (resource {ResourceId}, bucket {BucketStartUtc}) had a stale version — skipped, will retry next run.",
                                hold.Id,
                                entry.ResourceId,
                                entry.BucketStartUtc
                            );
                            return Result.Failure<ExpiryOutcome>(
                                Error.Conflict("BucketContention", "Bucket version is stale")
                            );
                        }

                        releasedDeltas.Add(entry);
                    }

                    foreach (var entry in releasedDeltas)
                    {
                        await ledgerRepository.AddAsync(
                            new CapacityLedgerEntry
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tenantId,
                                ResourceId = entry.ResourceId,
                                ReservationId = hold.ReservationId,
                                BookingHoldId = hold.Id,
                                BucketStartUtc = entry.BucketStartUtc,
                                DeltaQuantity = -entry.DeltaQuantity,
                                Reason = CapacityLedgerEntryReason.HoldExpired,
                            },
                            txCt
                        );
                    }

                    await historyRepository.AddAsync(
                        new BookingStatusHistory
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ReservationId = hold.ReservationId,
                            FromStatus = ReservationStatus.Held,
                            ToStatus = ReservationStatus.Expired,
                            TransitionCode = TransitionCode,
                            ActorId = null, // System-driven transition — Decision Register D-01.
                            ActorType = "System",
                            Reason = "Hold expired without conversion.",
                            CorrelationId = Guid.NewGuid(),
                        },
                        txCt
                    );

                    // T08 also transitions the Reservation itself (see this class's doc comment). Guarded
                    // WHERE Status = Held even though nothing else can have moved it off Held once this job
                    // has already won the hold's own CAS above — defensive for when Confirm/Cancel exist.
                    var reservationRows = await reservationRepository.TryExpireHeldReservationAsync(
                        tenantId,
                        hold.ReservationId,
                        txCt
                    );
                    if (reservationRows == 0)
                    {
                        logger.LogWarning(
                            "BookingHoldExpiryJob: hold {HoldId} expired and capacity was released, but reservation {ReservationId} "
                                + "was not in Held status — investigate this reservation's state.",
                            hold.Id,
                            hold.ReservationId
                        );
                    }

                    return Result.Success(ExpiryOutcome.Expired);
                },
                ct
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "BookingHoldExpiryJob: unexpected error processing hold {HoldId} — rolled back, will retry next run.",
                hold.Id
            );
            return ExpiryOutcome.Anomaly;
        }

        if (txResult.IsFailure)
        {
            return txResult.Error.Code switch
            {
                "AlreadyResolved" => ExpiryOutcome.AlreadyResolved,
                "BucketContention" => ExpiryOutcome.BucketContention,
                _ => ExpiryOutcome.Anomaly,
            };
        }

        try
        {
            // D-22: quota release is a cross-store compensating action outside this module's own
            // transaction (Entitlements owns a separate DbContext — the same boundary
            // CreateHoldCommandHandler crosses on acquire). The capacity release above is already
            // durably committed and correct at this point; a failure here leaks one quota slot
            // rather than risking a double-release or blocking the rest of the batch. Logged
            // loudly so it is operationally discoverable (matches D-23's Finance-failure
            // "ReconciliationRequired" posture — never roll back an already-committed local
            // transaction for a downstream compensating action's failure).
            await quotaCounterService.ReleaseReservationAsync(tenantId, QuotaResourceType, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "BookingHoldExpiryJob: hold {HoldId} expired and capacity was released, but the quota release "
                    + "failed for tenant {TenantId}. A quota slot may be leaked until investigated.",
                hold.Id,
                tenantId
            );
        }

        return ExpiryOutcome.Expired;
    }
}
