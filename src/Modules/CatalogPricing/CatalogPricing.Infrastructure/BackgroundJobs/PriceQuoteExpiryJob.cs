using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Infrastructure.BackgroundJobs;

/// <summary>
/// Converges stale active quotes to <c>Expired</c>. Capture still checks the UTC expiry boundary
/// directly, so scheduling delay can never convert an expired quote; this job makes operator reads
/// and repeated idempotent requests reflect the same lifecycle truth.
/// </summary>
[JobOwnership("CatalogPricing")]
public sealed class PriceQuoteExpiryJob(
    IPriceQuoteRepository quotes,
    IDateTimeProvider clock,
    ILogger<PriceQuoteExpiryJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "catalog-pricing-price-quote-expiry";

    /// <summary>Hourly, on the hour. Capture is the real-time integrity boundary; this is a
    /// bounded projection/lifecycle sweep and therefore does not need hold-expiry cadence.</summary>
    public string CronExpression => "0 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var nowUtc = clock.UtcNow;
        var tenantIds = await quotes.GetDistinctTenantIdsWithExpiredActiveQuotesAsync(nowUtc, ct);
        var expired = 0;
        var alreadyResolved = 0;
        var failed = 0;

        foreach (var tenantId in tenantIds)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var candidates = await quotes.GetExpiredActiveQuotesForTenantAsync(
                    tenantId,
                    nowUtc,
                    ct
                );
                foreach (var quote in candidates)
                {
                    var changed = await quotes.TryExpireAsync(tenantId, quote.Id, nowUtc, ct);
                    if (changed == 1)
                        expired++;
                    else
                        alreadyResolved++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                logger.LogError(
                    ex,
                    "PriceQuoteExpiryJob: tenant {TenantId} failed; later tenants continue and this tenant retries next sweep.",
                    tenantId
                );
            }
        }

        logger.LogInformation(
            "PriceQuoteExpiryJob: tenants={TenantCount} expired={Expired} alreadyResolved={AlreadyResolved} failed={Failed} at {NowUtc:O}.",
            tenantIds.Count,
            expired,
            alreadyResolved,
            failed,
            nowUtc
        );
    }
}
