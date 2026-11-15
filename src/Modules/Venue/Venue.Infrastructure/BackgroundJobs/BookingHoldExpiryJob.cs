using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>
/// T08 — expires <see cref="BookingHold"/> rows past <see cref="BookingHold.ExpiresAtUtc"/>,
/// releasing the resource capacity and quota slot they reserved (Decision Register D-24 "CAS
/// record and lock protocol", D-22 "EC-027: quota reached after quote, before confirm", D-01's
/// reconciled Reservation state machine).
///
/// Core correctness invariant (D-24): "the hold-expiry job decrements the bucket
/// <c>WHERE Version=@observed</c> and updates the hold <c>WHERE Status='Active'</c> — either
/// affecting 0 rows means the job takes no action, so a late job can never release a confirmed
/// allocation." Neither CAS is retried on staleness here — a stale read means someone else already
/// acted (Confirm converted the hold, an explicit release freed it, or another job instance already
/// expired it), not contention worth retrying through the way <c>CreateHoldCommandHandler</c>
/// retries the acquire-side CAS. The next scheduled run re-reads fresh and either finds nothing left
/// to do or tries again cleanly.
///
/// Multi-tenant execution: this background job runs in a background scope with no ambient HttpContext.
/// Every read/write here therefore explicitly handles tenant discovery and iteration via
/// repository query methods that safely bypass ambient tenant filters to process all tenant holds.
///
/// Reservation-level transition: <see cref="ReservationStatus.Expired"/>'s own doc comment records
/// "T08 (future). Set by the hold-expiry background job under a CAS/status guard" — so this job
/// also transitions the owning <see cref="Reservation"/> from <see cref="ReservationStatus.Held"/>
/// to <see cref="ReservationStatus.Expired"/>, not only the satellite <see cref="BookingHold"/> row.
/// See <see cref="IReservationRepository.TryExpireHeldReservationAsync"/> for why that update is
/// guarded the same way despite being unreachable-until-stale today.
///
/// Not this job's scope (unchanged by hold expiry): price-quote lifecycle,
/// <c>ConfirmReservationCommand</c>, composite/named-unit capacity, <c>Domain/Availability</c> and
/// <c>Domain/ConflictEngine</c>.
/// </summary>
[JobOwnership("Venue", "ResourceSchedulingBooking")]
public partial class BookingHoldExpiryJob(
    IBookingHoldRepository bookingHoldRepository,
    IResourceCapacityBucketRepository bucketRepository,
    ICapacityLedgerEntryRepository ledgerRepository,
    IBookingStatusHistoryRepository historyRepository,
    IReservationRepository reservationRepository,
    IQuotaCounterService quotaCounterService,
    IVenueUnitOfWork unitOfWork,
    ILogger<BookingHoldExpiryJob> logger
) : IAutoRegisteredJob
{
    // VEN-01B: shared constant — must match what Entitlements provisions, or the release below
    // silently targets a row that does not exist and the slot leaks.
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;
    private const string TransitionCode = "T08";

    /// <inheritdoc />
    public string JobId => "resource-scheduling-booking-hold-expiry";

    /// <summary>
    /// Every minute — <c>CreateHoldCommandHandler.HoldDuration</c> is a fixed 15-minute hold, so
    /// this needs sub-hold-lifetime granularity to release capacity promptly. Matches
    /// <c>WebhookRetryJob</c>'s cadence, the only other frequently-scheduled job in this codebase.
    /// </summary>
    public string CronExpression => "* * * * *";

    /// <summary>
    /// Sweeps expired active booking holds across tenants and releases reserved capacity and quota slots.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;

        var tenantIds = await bookingHoldRepository.GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
            nowUtc,
            ct
        );
        if (tenantIds.Count == 0)
        {
            logger.LogDebug("BookingHoldExpiryJob: no expired active holds for any tenant.");
            return;
        }

        var expiredCount = 0;
        var alreadyResolvedCount = 0;
        var bucketContentionCount = 0;
        var anomalyCount = 0;

        // R-04: explicit per-tenant loop — never a single cross-tenant sweep. One tenant's failure
        // is logged and skipped so every other tenant's expired holds still get processed this run.
        foreach (var tenantId in tenantIds)
        {
            try
            {
                var holds = await bookingHoldRepository.GetExpiredActiveHoldsForTenantAsync(
                    tenantId,
                    nowUtc,
                    ct
                );

                foreach (var hold in holds)
                {
                    var outcome = await TryExpireHoldAsync(tenantId, hold, ct);
                    switch (outcome)
                    {
                        case ExpiryOutcome.Expired:
                            expiredCount++;
                            break;
                        case ExpiryOutcome.AlreadyResolved:
                            alreadyResolvedCount++;
                            break;
                        case ExpiryOutcome.BucketContention:
                            bucketContentionCount++;
                            break;
                        default:
                            anomalyCount++;
                            break;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(
                    ex,
                    "BookingHoldExpiryJob: failed processing tenant {TenantId} — skipped, other tenants still processed this run.",
                    tenantId
                );
            }
        }

        if (
            expiredCount > 0
            || alreadyResolvedCount > 0
            || bucketContentionCount > 0
            || anomalyCount > 0
        )
        {
            logger.LogInformation(
                "BookingHoldExpiryJob: tenants={TenantCount} expired={Expired} alreadyResolved={AlreadyResolved} "
                    + "bucketContention={BucketContention} anomalies={Anomalies}",
                tenantIds.Count,
                expiredCount,
                alreadyResolvedCount,
                bucketContentionCount,
                anomalyCount
            );
        }
    }
}

