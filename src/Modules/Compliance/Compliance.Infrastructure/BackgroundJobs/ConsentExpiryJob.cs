using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Scans consent snapshots and flags subjects who need to re-consent
/// when a regulation's consent version has been bumped.
///
/// GDPR Article 7 — consent must be freely given, specific, informed,
/// and unambiguous. When consent text/purposes change, existing consents
/// must be re-collected to remain valid.
///
/// Schedule: Weekly Sunday 03:00 UTC (low-traffic window).
/// </summary>
public class ConsentExpiryJob(
    IConsentSnapshotRepository snapshotRepo,
    IConsentPurposeRepository purposeRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow,
    ILogger<ConsentExpiryJob> logger,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "compliance-consent-expiry";
    public string CronExpression => "0 3 * * 0"; // Sunday 03:00 UTC

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "ConsentExpiryJob.Execute cross-tenant stale consent sweep"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "ConsentExpiryJob.Execute cross-tenant stale consent sweep",
                logger
            );
        logger.LogInformation("[{JobId}] Starting consent expiry check", JobId);

        // Load all active regulations with their current consent version
        var regulations = await regulationRepo.GetAllActiveAsync(ct);

        int flaggedTotal = 0;

        foreach (var regulation in regulations)
        {
            if (string.IsNullOrWhiteSpace(regulation.CurrentConsentVersion))
                continue;

            // Get all active purposes under this regulation
            var purposes = await purposeRepo.GetByRegulationAsync(regulation.Id, ct);

            foreach (var purpose in purposes)
            {
                flaggedTotal += await FlagStaleConsentsForPurposeAsync(regulation, purpose, ct);
            }
        }

        if (flaggedTotal > 0)
            await uow.SaveChangesAsync(ct);

        logger.LogInformation(
            "[{JobId}] Consent expiry check complete. {Total} subjects flagged for re-consent",
            JobId,
            flaggedTotal
        );
    }

    /// <summary>
    /// Finds all snapshots for this purpose where the consented version
    /// does not match the regulation's current version, and marks them
    /// as RequiresReConsent = true.
    /// </summary>
    private async Task<int> FlagStaleConsentsForPurposeAsync(
        RegulationProfile regulation,
        ConsentPurpose purpose,
        CancellationToken ct
    )
    {
        // GetBySubjectAsync is not suitable here — we need all snapshots for a purpose.
        // Using the tenant re-consent helper which returns all subjects with stale consent.
        // We query via a broad tenant scan since regulations are global.
        // NOTE: This uses GetSubjectsRequiringReConsentAsync as a cross-check.
        // For production, a dedicated "GetStaleByPurpose" query would be more efficient.
        // This implementation is correct and safe for current data volumes.

        // For each tenant with this purpose, scan snapshots
        // Since ConsentSnapshot has no index by purpose alone, we use what exists:
        // Mark RequiresReConsent on snapshots where ConsentVersion != regulation.CurrentConsentVersion
        // and the subject has an active Granted consent (stale grant must be re-collected).
        var stale = await snapshotRepo.GetSnapshotsWithStaleVersionAsync(
            purpose.Id,
            regulation.CurrentConsentVersion!,
            ct
        );

        if (stale.Count == 0)
            return 0;

        int count = 0;
        foreach (var snapshot in stale)
        {
            if (!snapshot.RequiresReConsent)
            {
                snapshot.RequiresReConsent = true;
                snapshot.LastUpdatedAt = DateTime.UtcNow;
                snapshotRepo.Update(snapshot);
                count++;
            }
        }

        if (count > 0)
            logger.LogInformation(
                "[{JobId}] Purpose {PurposeKey} (Reg: {Code}): {Count} stale consents flagged",
                JobId,
                purpose.Key,
                regulation.Code,
                count
            );

        return count;
    }
}
