using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Venue.Domain.Interfaces;

namespace Venue.Infrastructure.BackgroundJobs;

/// <summary>
/// VEN-11B.2. Recomputes each tenant's booking-quota counters from source and pushes the result to
/// Entitlements.
///
/// This job is what makes two earlier decisions safe rather than merely convenient:
/// <list type="bullet">
/// <item><c>ConfirmReservationCommandHandler</c> (T06) confirms the quota slot AFTER its transaction
/// commits and only logs on failure, because a confirm has no inverse. That leaves <c>Reserved</c>
/// one too high and <c>Used</c> one too low until something recomputes them — this.</item>
/// <item><c>Used</c> has no reset step of its own. The monthly roll happens because reconciliation
/// re-anchors <c>UsagePeriodStartUtc</c> while writing the new period's count (VEN-11B.1).</item>
/// </list>
///
/// Module boundary: this lives in ResourceSchedulingBooking because RSB owns the source data —
/// booking history and holds — and pushes counts through <see cref="IQuotaCounterService"/>, the
/// same direction <c>BookingHoldExpiryJob</c> already travels for its quota release. Entitlements'
/// DbContext is never touched from here, and no cross-module query exists in either direction.
///
/// Both counts are recomputed and sent together. Sending only one would reintroduce the defect
/// VEN-11B.1 removed: the predecessor inferred <c>Reserved</c> as zero and would have released the
/// quota of every in-flight hold.
///
/// Per-tenant failure isolation is deliberate. A batch that dies on the first bad tenant silently
/// leaves every later tenant unreconciled, and the symptom — a tenant slowly drifting toward a
/// wrong quota — is invisible until someone reads the logs. Each tenant is its own unit of failure.
/// </summary>
[JobOwnership("Venue", "ResourceSchedulingBooking")]
public class BookingQuotaReconciliationJob(
    IBookingStatusHistoryRepository historyRepository,
    IBookingHoldRepository holdRepository,
    IQuotaCounterService quotaCounterService,
    IDateTimeProvider clock,
    ILogger<BookingQuotaReconciliationJob> logger
) : IAutoRegisteredJob
{
    /// <summary>The transition that consumes a monthly reservation slot: <c>Held → Confirmed</c>.</summary>
    private const string ConfirmationTransitionCode = "T06";

    private const string QuotaResourceType = QuotaResourceTypes.Reservation;

    /// <inheritdoc />
    public string JobId => "resource-scheduling-booking-quota-reconciliation";

    /// <summary>
    /// Hourly, on the hour. Deliberately not <c>BookingHoldExpiryJob</c>'s every-minute cadence:
    /// that job races a fixed 15-minute hold expiry and must release capacity promptly, whereas this
    /// one repairs drift that only exists when something has already failed. Hourly bounds the window
    /// in which a failed T06 quota confirm leaves a stale counter, without sweeping every tenant
    /// sixty times an hour to discover nothing changed.
    ///
    /// The schedule is overridable per deployment through the standard background-job configuration
    /// that all <see cref="IAutoRegisteredJob"/> implementations share; this is the default, not a
    /// hard-coded policy.
    /// </summary>
    public string CronExpression => "0 * * * *";

    /// <summary>
    /// Recomputes monthly used and active reserved reservation counts per tenant and reconciles Entitlements counters.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var (periodStartUtc, periodEndUtc) = CurrentUtcCalendarMonth(clock.UtcNow);

        var tenantIds = await GetTenantsToReconcileAsync(ct);
        if (tenantIds.Count == 0)
        {
            logger.LogInformation(
                "BookingQuotaReconciliationJob: no tenant activity for period {PeriodStart:O} — nothing to reconcile.",
                periodStartUtc
            );
            return;
        }

        var reconciled = 0;
        var skipped = 0;
        var failed = 0;

        foreach (var tenantId in tenantIds)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var used = await historyRepository.CountTransitionsForTenantAsync(
                    tenantId,
                    ConfirmationTransitionCode,
                    periodStartUtc,
                    periodEndUtc,
                    ct
                );
                var reserved = await holdRepository.CountActiveForTenantAsync(tenantId, ct);

                var applied = await quotaCounterService.ReconcileAsync(
                    tenantId,
                    QuotaResourceType,
                    used,
                    reserved,
                    periodStartUtc,
                    ct
                );

                if (applied)
                {
                    reconciled++;
                    logger.LogInformation(
                        "BookingQuotaReconciliationJob: tenant {TenantId} reconciled for period {PeriodStart:O} — "
                            + "Used={Used}, Reserved={Reserved}.",
                        tenantId,
                        periodStartUtc,
                        used,
                        reserved
                    );
                }
                else
                {
                    // Not an error: no counter may be provisioned, a newer period may already be
                    // anchored, or a live counter delta may have won the compare-and-set race. The
                    // latter is retried from a fresh source count on the next sweep.
                    skipped++;
                    logger.LogDebug(
                        "BookingQuotaReconciliationJob: tenant {TenantId} not reconciled for period {PeriodStart:O} "
                            + "(no counter provisioned, newer period anchored, or concurrent counter activity). "
                            + "Used={Used}, Reserved={Reserved}.",
                        tenantId,
                        periodStartUtc,
                        used,
                        reserved
                    );
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                logger.LogError(
                    ex,
                    "BookingQuotaReconciliationJob: tenant {TenantId} failed to reconcile for period {PeriodStart:O}. "
                        + "Its quota counter remains as it was; the next sweep will retry. Continuing with the remaining tenants.",
                    tenantId,
                    periodStartUtc
                );
            }
        }

        logger.LogInformation(
            "BookingQuotaReconciliationJob: period {PeriodStart:O} — tenants={TenantCount} reconciled={Reconciled} "
                + "skipped={Skipped} failed={Failed}.",
            periodStartUtc,
            tenantIds.Count,
            reconciled,
            skipped,
            failed
        );
    }

    /// <summary>
    /// The union of tenants with any booking history and tenants with any hold history. Discovery is
    /// intentionally broader than the two count predicates. Prior-period history is needed to roll
    /// <c>Used</c> to zero in a quiet month, while resolved holds are needed to repair a failed
    /// post-commit quota release after no Active row remains.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> GetTenantsToReconcileAsync(CancellationToken ct)
    {
        var withBookingHistory = await historyRepository.GetDistinctTenantIdsWithActivityAsync(ct);
        var withHoldHistory = await holdRepository.GetDistinctTenantIdsWithActivityAsync(ct);

        return withBookingHistory.Union(withHoldHistory).ToList();
    }

    /// <summary>
    /// The half-open UTC calendar month containing <paramref name="nowUtc"/> — the period definition
    /// approved on 2026-08-27. Constructed from year and month alone so the boundary is exactly
    /// midnight on the first, and month 12 rolls into January of the following year rather than
    /// producing an invalid month 13.
    /// </summary>
    private static (DateTime StartUtc, DateTime EndUtc) CurrentUtcCalendarMonth(DateTime nowUtc)
    {
        var start = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        return (start, start.AddMonths(1));
    }
}
