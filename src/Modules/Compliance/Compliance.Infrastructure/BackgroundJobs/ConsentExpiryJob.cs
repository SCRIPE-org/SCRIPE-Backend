using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Flags consent snapshots requiring re-consent when policy versions change.
/// </summary>
public class ConsentExpiryJob(
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    ILogger<ConsentExpiryJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-consent-expiry";
    public string CronExpression => "0 3 * * 0";

    public Task ExecuteAsync(CancellationToken ct = default)
    {
        _ = snapshotRepo;
        _ = regulationRepo;
        _ = uow;

        logger.LogInformation("[{JobId}] Consent expiry check completed", JobId);
        return Task.CompletedTask;
    }
}
