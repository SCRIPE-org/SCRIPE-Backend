using Compliance.Application.Common;
using Compliance.Domain.Interfaces;
using Core.Application.Documents;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Purges expired encrypted DSR export artifacts from blob storage and clears legacy DB payloads
/// and download URLs past the configured retention TTL.
/// </summary>
public class DsrExportCleanupJob(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    IConfiguration configuration,
    ILogger<DsrExportCleanupJob> logger,
    IRlsElevationScope? rlsElevation = null,
    IArtifactStorageService? artifactStorage = null
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-export-cleanup";
    public string CronExpression => "0 1 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.ComplianceDsr,
            "DsrExportCleanupJob.Execute"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.ComplianceDsr,
                "DsrExportCleanupJob.Execute"
            );

        var hours = DsrExportArtifactHelper.ResolveRetentionHours(configuration);
        var retentionTtl = TimeSpan.FromHours(hours);
        var threshold = DateTime.UtcNow.Subtract(retentionTtl);
        var expired = await dsrRepo.GetExpiredExportsAsync(threshold, ct);

        foreach (var dsr in expired)
        {
            if (artifactStorage is not null)
            {
                var blobKey = DsrExportArtifactHelper.BuildBlobKey(dsr.TenantId, dsr.Id);
                await artifactStorage.DeleteAsync(
                    DsrExportArtifactHelper.ContainerName,
                    blobKey,
                    ct
                );
            }

            dsr.ExportFileUrl = null;
            dsr.ExportDataJson = null;
            dsrRepo.Update(dsr);
        }

        await uow.SaveChangesAsync(ct);

        var prunedOrphans = 0;
        if (artifactStorage is not null)
        {
            prunedOrphans = await artifactStorage.DeleteExpiredPrefixAsync(
                DsrExportArtifactHelper.ContainerName,
                "dsr/",
                ArtifactStorageCategory.Dsr,
                retentionTtl,
                ct
            );
        }

        logger.LogInformation(
            "[{JobId}] Cleaned {Count} expired DSR export records and {OrphanCount} expired DSR blobs (TTL: {Hours}h)",
            JobId,
            expired.Count,
            prunedOrphans,
            hours
        );
    }
}
