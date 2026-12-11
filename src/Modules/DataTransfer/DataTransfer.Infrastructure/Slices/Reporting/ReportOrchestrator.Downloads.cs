using System.Text.Json;
using Core.Application.Common;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Expiry, feature, permission, record-scope/BoundGrant clearance, and audit-logged
/// artifact download streaming for <see cref="ReportOrchestrator"/>.
/// </summary>
public sealed partial class ReportOrchestrator
{
    /// <inheritdoc />
    public async Task<Result<DataExchangeStreamFile>> DownloadReportJobAsync(
        Guid jobId,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );
        }

        if (!HasPerm("datatransfer.jobs.view"))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.view."
                )
            );
        }

        var job = await _db
            .Jobs.AsNoTracking()
            .FirstOrDefaultAsync(
                j =>
                    j.Id == jobId
                    && !j.IsDeleted
                    && j.TenantId == tenantId
                    && j.ImportMode == ReportImportModeMarker,
                ct
            );

        if (job is null)
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound("DataTransfer.JobNotFound", "Report job not found.")
            );
        }

        if (job.ExpiresAtUtc <= DateTime.UtcNow)
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound(
                    "DataTransfer.ArtifactExpired",
                    "Requested report artifact has expired."
                )
            );
        }

        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.FeatureDisabled",
                    "Reporting export feature is not enabled for this edition."
                )
            );
        }

        var providerResult = ResolveProviderResult(job.EntityKey);
        if (providerResult.IsFailure)
            return Result.Failure<DataExchangeStreamFile>(providerResult.Error);

        var desc = providerResult.Value.Descriptor;
        if (
            !string.IsNullOrWhiteSpace(desc.RequiredFeature)
            && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeature, ct)
        )
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.FeatureDisabled",
                    $"Feature '{desc.RequiredFeature}' is not enabled for this tenant."
                )
            );
        }

        if (!HasPerm(desc.RequiredPermission))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    $"Missing required report permission '{desc.RequiredPermission}'."
                )
            );
        }

        var creatorSnapshot = DataTransferSecurityHelper.TryParseActorSnapshot(
            job.ActorSnapshotJson
        );
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var creatorUserId = job.CreatedBy ?? creatorSnapshot?.UserId;
            if (creatorUserId == Guid.Empty)
                creatorUserId = null;

            var isCreator =
                creatorUserId.HasValue && creatorUserId.Value == (_currentUser.Id ?? Guid.Empty);
            string[] permissionCodes = [desc.RequiredPermission];

            if (
                !isCreator
                && DataTransferSecurityHelper.RequiresCreatorScopedAccess(
                    _currentUser,
                    permissionCodes,
                    tenantId
                )
            )
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Restricted record scope restricts report artifact downloads to jobs you created."
                    )
                );
            }

            if (creatorSnapshot is not null)
            {
                var scopeClearance =
                    DataTransferSecurityHelper.ValidateCallerScopeAndGrantClearance(
                        _currentUser,
                        creatorSnapshot,
                        permissionCodes,
                        tenantId
                    );
                if (scopeClearance.IsFailure)
                    return Result.Failure<DataExchangeStreamFile>(scopeClearance.Error);
            }
        }

        if (string.IsNullOrWhiteSpace(job.ExportBlobKey))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound(
                    "DataTransfer.ArtifactUnavailable",
                    "Requested report artifact is unavailable or expired."
                )
            );
        }

        Stream? stream;
        try
        {
            stream = await _artifactStorage.DownloadAsync(BlobContainer, job.ExportBlobKey, ct);
        }
        catch (Exception ex)
            when (OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.ServiceUnavailable(
                    "DataTransfer.StorageUnavailable",
                    "Temporary storage outage while downloading report artifact. Please retry."
                )
            );
        }

        if (stream is null)
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound(
                    "DataTransfer.ArtifactUnavailable",
                    "Requested report artifact could not be loaded from storage."
                )
            );
        }

        await _auditService.LogSecurityEventAsync(
            "REPORT_DOWNLOAD",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    JobId = job.Id,
                    ReportKey = desc.ReportKey,
                    FileFormat = job.FileFormat,
                }
            ),
            ct
        );

        var fileName = !string.IsNullOrWhiteSpace(job.OriginalFileName)
            ? job.OriginalFileName!
            : $"{desc.ReportKey.Replace('.', '-')}-report-{job.Id:N}.{job.FileFormat}";

        return Result.Success(
            new DataExchangeStreamFile(stream, FormatToContentType(job.FileFormat), fileName)
        );
    }
}
