using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Reclaims abandoned batch quota reservation leases whose TTL has elapsed so crashed imports
/// never permanently starve tenant quota counters.
/// </summary>
public sealed class QuotaLeaseExpiryCleanupJob : IAutoRegisteredJob
{
    private readonly IQuotaCounterService _quotaCounterService;
    private readonly ILogger<QuotaLeaseExpiryCleanupJob> _logger;

    public QuotaLeaseExpiryCleanupJob(
        IQuotaCounterService quotaCounterService,
        ILogger<QuotaLeaseExpiryCleanupJob> logger
    )
    {
        _quotaCounterService = quotaCounterService;
        _logger = logger;
    }

    public string JobId => "entitlements-quota-lease-expiry-cleanup";
    public string CronExpression => "*/15 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var released = await _quotaCounterService.ReleaseExpiredReservationLeasesAsync(ct);
        if (released > 0)
        {
            _logger.LogInformation(
                "Released {Count} expired QuotaReservationLease hold(s).",
                released
            );
        }
    }
}
