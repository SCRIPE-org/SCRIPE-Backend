using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Mapping;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Job ledger querying, artifact download streaming, and cooperative cancellation
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Returns a paginated history of Data Exchange jobs for the current tenant.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Requested page size (clamped between 1 and 100).</param>
    /// <param name="entityKey">Optional entity key filter.</param>
    /// <param name="search">Optional case-insensitive text search.</param>
    /// <param name="status">Optional lifecycle status filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Paged list of job DTOs.</returns>
    public async Task<Result<PagedResult<DataTransferJobDto>>> ListJobsAsync(
        int page,
        int pageSize,
        string? entityKey,
        string? search = null,
        DataTransferJobStatus? status = null,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<PagedResult<DataTransferJobDto>>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<PagedResult<DataTransferJobDto>>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.view."
                )
            );

        var clampedPage = Math.Max(1, page);
        var clampedSize = Math.Clamp(
            pageSize,
            1,
            Math.Min(100, PagedResult<DataTransferJobDto>.MaxPageSize)
        );

        var query = _db.Jobs.AsNoTracking().Where(j => !j.IsDeleted && j.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(entityKey))
        {
            var canonicalKey = TryResolveProvider(entityKey, out var prov)
                ? prov.EntityKey
                : entityKey.Trim();
            query = query.Where(j => j.EntityKey == canonicalKey);
        }

        if (status.HasValue)
            query = query.Where(j => j.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLikePattern(search.Trim())}%";
            query = query.Where(j =>
                EF.Functions.Like(j.EntityKey, pattern)
                || (j.OriginalFileName != null && EF.Functions.Like(j.OriginalFileName, pattern))
                || (j.ErrorSummary != null && EF.Functions.Like(j.ErrorSummary, pattern))
                || EF.Functions.Like(j.ImportMode, pattern)
                || EF.Functions.Like(j.FileFormat, pattern)
            );
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((clampedPage - 1) * clampedSize)
            .Take(clampedSize)
            .ToListAsync(ct);

        return Result.Success(
            new PagedResult<DataTransferJobDto>(
                rows.Select(MapJob).ToList(),
                total,
                clampedPage,
                clampedSize
            )
        );
    }

    /// <summary>
    /// Gets detailed status and counters for a single Data Exchange job owned by the current tenant.
    /// </summary>
    /// <param name="jobId">Job identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Job status DTO or not-found/forbidden failure result.</returns>
    public async Task<Result<DataTransferJobDto>> GetJobAsync(
        Guid jobId,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.view."
                )
            );

        var job = await _db
            .Jobs.AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId, ct);
        return job is null
            ? Result.Failure<DataTransferJobDto>(
                Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found.")
            )
            : Result.Success(MapJob(job));
    }

    /// <summary>
    /// Downloads an expired-safe rejected-rows workbook or exported spreadsheet stream for a job.
    /// </summary>
    /// <param name="jobId">Job identifier.</param>
    /// <param name="artifactKind">Artifact kind (<c>rejected</c> or <c>export</c>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Stream artifact descriptor or not-found/forbidden failure result.</returns>
    public async Task<Result<DataExchangeStreamFile>> DownloadArtifactAsync(
        Guid jobId,
        string artifactKind,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeStreamFile>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.view."
                )
            );

        var job = await _db
            .Jobs.AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId, ct);
        if (job is null)
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found.")
            );

        if (string.Equals(job.ImportMode, "Report", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Validation(
                    "DataTransfer.UseReportsEndpoint",
                    "Report artifacts must be downloaded via /api/v1/reports/jobs/{id}/download."
                )
            );
        }

        if (job.ExpiresAtUtc <= DateTime.UtcNow)
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound("DataTransfer.ArtifactExpired", "Requested artifact has expired.")
            );

        var isRejected = string.Equals(
            artifactKind,
            "rejected",
            StringComparison.OrdinalIgnoreCase
        );
        var isExport = string.Equals(artifactKind, "export", StringComparison.OrdinalIgnoreCase);
        if (!isRejected && !isExport)
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Validation(
                    "DataTransfer.InvalidArtifactKind",
                    $"Unsupported artifact kind '{artifactKind}'. Expected 'rejected' or 'export'."
                )
            );
        }

        var requiredFeature = isRejected ? "DataTransfer.Import" : "DataTransfer.Export";
        if (!await IsFeatureEnabledAsync(tenantId, requiredFeature, ct))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.Forbidden(
                    "DataTransfer.FeatureDisabled",
                    $"Feature '{requiredFeature}' is not enabled for this edition."
                )
            );
        }

        if (job.IsMultiSheet)
        {
            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.MultiSheetMigration", ct))
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.FeatureDisabled",
                        "Multi-sheet migration feature is not enabled for this edition."
                    )
                );
            }

            if (!HasPerm("datatransfer.migrations.execute"))
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Missing permission datatransfer.migrations.execute."
                    )
                );
            }
        }

        var (parsedSheets, _) = ParseJobPlanAndLeases(job);
        var entityKeysToVerify = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            job.EntityKey,
        };
        foreach (var sheet in parsedSheets)
        {
            if (!string.IsNullOrWhiteSpace(sheet.EntityKey))
                entityKeysToVerify.Add(sheet.EntityKey);
        }

        var verifiedDescriptors =
            new List<(DataExchangeEntityDescriptor Descriptor, string ActionPermission)>();
        foreach (var entityKey in entityKeysToVerify)
        {
            var providerResult = ResolveProviderResult(entityKey);
            if (providerResult.IsFailure)
                return Result.Failure<DataExchangeStreamFile>(providerResult.Error);

            DataExchangeEntityDescriptor desc;
            using (BeginTenantScopedRls("DataExchangeOrchestrator.DownloadArtifactDescriptor"))
            {
                desc = await providerResult.Value.GetDescriptorAsync(tenantId, ct);
            }
            if (
                !string.IsNullOrWhiteSpace(desc.RequiredFeatureKey)
                && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeatureKey, ct)
            )
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.FeatureDisabled",
                        $"Feature '{desc.RequiredFeatureKey}' is not enabled for this tenant."
                    )
                );
            }

            if (!HasPerm(desc.RequiredViewPermission))
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        $"Missing entity view permission '{desc.RequiredViewPermission}'."
                    )
                );
            }

            var actionPerm = isRejected
                ? desc.RequiredImportPermission
                : desc.RequiredExportPermission;
            if (!HasPerm(actionPerm))
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        $"Missing entity permission '{actionPerm}'."
                    )
                );
            }

            verifiedDescriptors.Add((desc, actionPerm));
        }

        var creatorSnapshot = TryParseSnapshot(job.ActorSnapshotJson);
        if (!_currentUser.IsSystemProtectedUser)
        {
            var creatorUserId = job.CreatedBy ?? creatorSnapshot?.UserId;
            if (creatorUserId == Guid.Empty)
                creatorUserId = null;

            var isCreator =
                creatorUserId.HasValue && creatorUserId.Value == (_currentUser.Id ?? Guid.Empty);

            if (!isCreator && RequiresCreatorScopedJobAccess(verifiedDescriptors, tenantId))
            {
                return Result.Failure<DataExchangeStreamFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Restricted record scope restricts artifact downloads to jobs you created."
                    )
                );
            }

            if (creatorSnapshot is not null)
            {
                var scopeClearance = ValidateCallerRecordScopeAndGrantClearance(
                    creatorSnapshot,
                    verifiedDescriptors,
                    tenantId
                );
                if (scopeClearance.IsFailure)
                    return Result.Failure<DataExchangeStreamFile>(scopeClearance.Error);
            }
        }

        if (!_currentUser.IsSystemProtectedUser)
        {
            var flsGate = await ValidateDownloadArtifactFieldClearanceAsync(
                job,
                parsedSheets,
                entityKeysToVerify,
                isRejected,
                tenantId,
                ct
            );
            if (flsGate.IsFailure)
                return Result.Failure<DataExchangeStreamFile>(flsGate.Error);
        }

        var blobKey = isRejected ? job.RejectedBlobKey : job.ExportBlobKey;
        if (string.IsNullOrWhiteSpace(blobKey))
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound(
                    "DataTransfer.ArtifactUnavailable",
                    "Requested artifact is unavailable or expired."
                )
            );

        Stream? stream;
        try
        {
            stream = await _blobStorage.DownloadAsync(BlobContainer, blobKey, ct);
        }
        catch (Exception ex)
            when (OwaspSpreadsheetSecurityValidator.IsStorageTransportException(ex))
        {
            return Result.Failure<DataExchangeStreamFile>(
                Error.ServiceUnavailable(
                    "DataTransfer.StorageUnavailable",
                    "Temporary storage outage while downloading artifact. Please retry."
                )
            );
        }

        if (stream is null)
            return Result.Failure<DataExchangeStreamFile>(
                Error.NotFound(
                    "DataTransfer.ArtifactUnavailable",
                    "Requested artifact could not be loaded from storage."
                )
            );

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_ARTIFACT_DOWNLOAD",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    JobId = job.Id,
                    EntityKey = job.EntityKey,
                    ArtifactKind = isRejected ? "rejected" : "export",
                    FileFormat = job.FileFormat,
                }
            ),
            ct
        );

        var fileName = isRejected
            ? $"{job.EntityKey.Replace('.', '-')}-rejected-{job.Id:N}.xlsx"
            : $"{job.EntityKey.Replace('.', '-')}-export-{job.Id:N}.{job.FileFormat}";

        return Result.Success(
            new DataExchangeStreamFile(
                stream,
                FormatToContentType(ParseFormat(isRejected ? "xlsx" : job.FileFormat)),
                fileName
            )
        );
    }

    private async Task<Result> ValidateDownloadArtifactFieldClearanceAsync(
        DataTransferJob job,
        IReadOnlyList<DataExchangeSheetMappingInputDto> parsedSheets,
        IReadOnlySet<string> entityKeysToVerify,
        bool isRejected,
        Guid tenantId,
        CancellationToken ct
    )
    {
        DataTransferActorSnapshot? creatorSnapshot = null;
        if (!string.IsNullOrWhiteSpace(job.ActorSnapshotJson))
        {
            creatorSnapshot = TryParseSnapshot(job.ActorSnapshotJson);
        }

        HashSet<string>? selectedExportCols = null;
        Dictionary<string, HashSet<string>>? mappedImportColsByEntity = null;

        if (!isRejected && !string.IsNullOrWhiteSpace(job.MappingJson))
        {
            try
            {
                var exportReq = JsonSerializer.Deserialize<DataExchangeExportRequestDto>(
                    job.MappingJson,
                    JsonOpts
                );
                if (exportReq?.SelectedColumns is { Count: > 0 })
                    selectedExportCols = exportReq.SelectedColumns.ToHashSet(
                        StringComparer.OrdinalIgnoreCase
                    );
            }
            catch (JsonException)
            {
                selectedExportCols = null;
            }
        }
        else if (isRejected)
        {
            mappedImportColsByEntity = new Dictionary<string, HashSet<string>>(
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var sheet in parsedSheets)
            {
                if (!mappedImportColsByEntity.TryGetValue(sheet.EntityKey, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    mappedImportColsByEntity[sheet.EntityKey] = set;
                }
                foreach (var m in sheet.Mappings)
                {
                    if (!string.IsNullOrWhiteSpace(m.TargetFieldKey))
                        set.Add(m.TargetFieldKey);
                }
            }

            if (mappedImportColsByEntity.Count == 0 && !string.IsNullOrWhiteSpace(job.MappingJson))
            {
                try
                {
                    var singleMappings = JsonSerializer.Deserialize<
                        List<DataExchangeColumnMapping>
                    >(job.MappingJson, JsonOpts);
                    if (singleMappings is { Count: > 0 })
                    {
                        mappedImportColsByEntity[job.EntityKey] = singleMappings
                            .Where(m => !string.IsNullOrWhiteSpace(m.TargetFieldKey))
                            .Select(m => m.TargetFieldKey)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    }
                }
                catch (JsonException)
                {
                    // Fallback to full entity verification when mapping payload is unavailable
                }
            }
        }

        var callerCanViewSensitive = _currentUser.HasPermission("custom-fields.view-sensitive");
        var creatorCouldViewSensitive =
            creatorSnapshot is null
            || creatorSnapshot.CanViewSensitiveCustomFields
            || creatorSnapshot.IsSystemProtectedUser;
        var effectiveCreatorSnapshot = creatorSnapshot
            ?? new DataTransferActorSnapshot(
                UserId: Guid.Empty,
                Username: "unknown",
                IsOperationalUser: true,
                IsSuperUser: false,
                IsSystemProtectedUser: false,
                ClaimTenantId: tenantId,
                ContextTenantId: tenantId,
                TenantHierarchyPath: null,
                IncludeChildTenants: false,
                IpAddress: null,
                UserAgent: null,
                Roles: [],
                Permissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                IsMembershipContext: false,
                RestrictedFields: new Dictionary<string, List<string>>(
                    StringComparer.OrdinalIgnoreCase
                ),
                PermissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                CanViewSensitiveCustomFields: true,
                EffectivePermissions: new HashSet<string>(
                    ["custom-fields.view-sensitive"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        static bool HasRestrictedFieldMatch(IReadOnlySet<string> set, string field)
        {
            if (set.Contains(field))
                return true;

            return field.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                ? set.Contains(field[3..])
                : set.Contains("cf:" + field);
        }

        foreach (var entityKey in entityKeysToVerify)
        {
            var providerResult = ResolveProviderResult(entityKey);
            if (providerResult.IsFailure)
                return Result.Failure(providerResult.Error);

            DataExchangeEntityDescriptor rawDesc;
            using (BeginTenantScopedRls("DataExchangeOrchestrator.DownloadArtifactFieldDescriptor"))
            {
                rawDesc = await providerResult.Value.GetDescriptorAsync(tenantId, ct);
            }
            var permissionResource = ResolvePermissionResource(rawDesc);
            var callerRestrictedRaw = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                permissionResource,
                ct
            );
            var callerRestricted = ExpandColumnAliases(callerRestrictedRaw, rawDesc.Columns);
            var callerAllowedCfKeys = (
                await _customFieldBridge.GetCustomFieldColumnsAsync(
                    entityKey,
                    permissionResource,
                    ct
                )
            )
                .Select(c => c.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            HashSet<string>? artifactFields = null;
            if (!isRejected)
            {
                artifactFields = selectedExportCols;
            }
            else if (
                mappedImportColsByEntity is not null
                && mappedImportColsByEntity.TryGetValue(entityKey, out var mappedSet)
            )
            {
                artifactFields = mappedSet;
            }

            if (callerRestricted.Count > 0)
            {
                HashSet<string>? creatorRestrictedRaw = null;
                var normalizedTargetResource =
                    Core.Application.Abstractions.PermissionResourceNormalizer.ExtractResource(
                        permissionResource
                    );
                if (creatorSnapshot?.RestrictedFields is not null)
                {
                    foreach (var kv in creatorSnapshot.RestrictedFields)
                    {
                        var normalizedKey =
                            Core.Application.Abstractions.PermissionResourceNormalizer.ExtractResource(
                                kv.Key
                            );
                        if (
                            string.Equals(
                                kv.Key,
                                permissionResource,
                                StringComparison.OrdinalIgnoreCase
                            )
                            || (
                                !string.IsNullOrEmpty(normalizedTargetResource)
                                && string.Equals(
                                    normalizedKey,
                                    normalizedTargetResource,
                                    StringComparison.OrdinalIgnoreCase
                                )
                            )
                        )
                        {
                            creatorRestrictedRaw ??= new HashSet<string>(
                                StringComparer.OrdinalIgnoreCase
                            );
                            foreach (var f in kv.Value)
                                creatorRestrictedRaw.Add(f);
                        }
                    }
                }

                var creatorRestricted = creatorRestrictedRaw is null
                    ? null
                    : ExpandColumnAliases(creatorRestrictedRaw, rawDesc.Columns);

                if (artifactFields is not null)
                {
                    foreach (var field in artifactFields)
                    {
                        if (
                            HasRestrictedFieldMatch(callerRestricted, field)
                            && (
                                creatorRestricted is null
                                || !HasRestrictedFieldMatch(creatorRestricted, field)
                            )
                        )
                        {
                            return Result.Failure(
                                Error.Forbidden(
                                    "DataTransfer.Forbidden",
                                    $"Field-level security blocks downloading restricted field '{field}'."
                                )
                            );
                        }
                    }
                }
                else
                {
                    var exportableStandardCols = rawDesc
                        .Columns.Where(c =>
                            isRejected || c.Direction != DataExchangeFieldDirection.ImportOnly
                        )
                        .Select(c => c.Key);
                    foreach (var field in exportableStandardCols)
                    {
                        if (
                            HasRestrictedFieldMatch(callerRestricted, field)
                            && (
                                creatorRestricted is null
                                || !HasRestrictedFieldMatch(creatorRestricted, field)
                            )
                        )
                        {
                            return Result.Failure(
                                Error.Forbidden(
                                    "DataTransfer.Forbidden",
                                    $"Field-level security blocks downloading restricted field '{field}'."
                                )
                            );
                        }
                    }

                    // Standard ImportOnly columns (and any aliases registered on them) are never exported,
                    // so ignore restrictions scoped strictly to them.
                    var importOnlyCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (!isRejected)
                    {
                        foreach (
                            var col in rawDesc.Columns.Where(c =>
                                c.Direction == DataExchangeFieldDirection.ImportOnly
                            )
                        )
                        {
                            AddColumnKeyAndAliases(col, importOnlyCols);
                        }
                    }

                    foreach (var restrictedKey in callerRestricted)
                    {
                        if (
                            !HasRestrictedFieldMatch(importOnlyCols, restrictedKey)
                            && (
                                creatorRestricted is null
                                || !HasRestrictedFieldMatch(creatorRestricted, restrictedKey)
                            )
                        )
                        {
                            return Result.Failure(
                                Error.Forbidden(
                                    "DataTransfer.Forbidden",
                                    $"Field-level security blocks downloading restricted field '{restrictedKey}'."
                                )
                            );
                        }
                    }
                }
            }

            HashSet<string> creatorCfKeys;
            using (DataExchangeAmbientContext.Begin(effectiveCreatorSnapshot))
            {
                creatorCfKeys = (
                    await _customFieldBridge.GetCustomFieldColumnsAsync(
                        entityKey,
                        permissionResource,
                        ct
                    )
                )
                    .Select(c => c.Key)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            if (!isRejected)
            {
                var exportedCfKeys = artifactFields is null
                    ? creatorCfKeys
                    : creatorCfKeys.Where(artifactFields.Contains);
                if (exportedCfKeys.Any(k => !callerAllowedCfKeys.Contains(k)))
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Field-level security or missing permission 'custom-fields.view-sensitive' blocks downloading this export artifact."
                        )
                    );
                }

                if (
                    creatorCouldViewSensitive
                    && !callerCanViewSensitive
                    && artifactFields is not null
                    && artifactFields.Any(k =>
                        k.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Missing permission 'custom-fields.view-sensitive' to download artifacts generated with sensitive custom fields."
                        )
                    );
                }
            }
            else if (artifactFields is not null)
            {
                if (
                    creatorCfKeys
                        .Where(artifactFields.Contains)
                        .Any(k => !callerAllowedCfKeys.Contains(k))
                )
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Field-level security or missing permission 'custom-fields.view-sensitive' blocks downloading this artifact."
                        )
                    );
                }

                if (
                    creatorCouldViewSensitive
                    && !callerCanViewSensitive
                    && artifactFields.Any(k =>
                        k.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Missing permission 'custom-fields.view-sensitive' to download artifacts generated with sensitive custom fields."
                        )
                    );
                }
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Requests cancellation of a queued or running job, releasing queued quota holds immediately.
    /// </summary>
    /// <param name="jobId">Target job identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated job DTO or validation/not-found/forbidden failure result.</returns>
    public async Task<Result<DataTransferJobDto>> CancelJobAsync(
        Guid jobId,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.jobs.manage"))
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.manage."
                )
            );

        var job = await _db.Jobs.FirstOrDefaultAsync(
            j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId,
            ct
        );
        if (job is null)
            return Result.Failure<DataTransferJobDto>(
                Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found.")
            );

        var wasQueued = false;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (job.Status == DataTransferJobStatus.Cancelled)
            {
                _cancellationRegistry?.RequestCancel(job.Id);
                return Result.Success(MapJob(job));
            }

            if (job.Status is not (DataTransferJobStatus.Queued or DataTransferJobStatus.Running))
            {
                return Result.Failure<DataTransferJobDto>(
                    Error.Validation(
                        "DataTransfer.JobNotCancellable",
                        $"Job in status '{job.Status}' cannot be cancelled."
                    )
                );
            }

            wasQueued = job.Status == DataTransferJobStatus.Queued;
            job.Status = DataTransferJobStatus.Cancelled;
            job.ErrorSummary = wasQueued
                ? "Cancelled by user before processing started."
                : "Cancellation requested by user; halting at current chunk boundary.";
            if (wasQueued)
                job.CompletedAtUtc ??= DateTime.UtcNow;
            job.RowVersion = Guid.NewGuid().ToByteArray();

            try
            {
                await _db.SaveChangesAsync(ct);
                break;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 2)
            {
                await _db.Entry(job).ReloadAsync(ct);
            }
        }

        _cancellationRegistry?.RequestCancel(job.Id);

        if (wasQueued)
        {
            var (_, leaseSpecs) = ParseJobPlanAndLeases(job);
            await ReconcileJobLeasesAsync(
                leaseSpecs,
                job,
                state: null,
                useZeroConfirmedCount: true,
                ct
            );
        }

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_JOB_CANCELLED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    JobId = job.Id,
                    EntityKey = job.EntityKey,
                    WasQueued = wasQueued,
                }
            ),
            ct
        );

        return Result.Success(MapJob(job));
    }

    private static DataTransferJobDto MapJob(DataTransferJob job) => job.ToJobDto();

    private static DataExchangeExecuteImportResponseDto BuildJobResult(
        DataTransferJob job,
        int cascadeDeferredRows
    ) =>
        new(
            JobId: job.Id,
            Status: job.Status,
            ExecutedSynchronously: true,
            TotalRows: job.TotalRows,
            CommittedRows: job.CommittedRows,
            CreatedRows: job.CreatedRows,
            UpdatedRows: job.UpdatedRows,
            RejectedRows: job.RejectedRows,
            CascadeDeferredRows: cascadeDeferredRows,
            HasRejectedWorkbook: !string.IsNullOrWhiteSpace(job.RejectedBlobKey),
            RejectedDownloadPath: !string.IsNullOrWhiteSpace(job.RejectedBlobKey)
                ? $"/api/v1/data-transfer/jobs/{job.Id}/download/rejected"
                : null,
            ErrorSummary: job.ErrorSummary,
            EphemeralCredentials: null,
            ProcessedRows: job.ProcessedRows
        );

    private bool RequiresCreatorScopedJobAccess(
        IReadOnlyList<(
            DataExchangeEntityDescriptor Descriptor,
            string ActionPermission
        )> verifiedDescriptors,
        Guid tenantId
    )
    {
        var candidateKeys = BuildCandidateScopeKeys(verifiedDescriptors);
        var normalizedCandidates = BuildNormalizedCandidates(candidateKeys);

        if (
            HasRestrictedRecordScope(_currentUser.PermissionRecordScopes, normalizedCandidates)
            || HasRestrictedRecordScope(_currentUser.PermissionScopes, normalizedCandidates)
        )
        {
            return true;
        }

        if (_currentUser.BoundGrants is { Count: > 0 })
        {
            var now = DateTime.UtcNow;
            var relevantActionCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "datatransfer.jobs.view",
            };
            foreach (var (desc, actionPerm) in verifiedDescriptors)
            {
                if (!string.IsNullOrWhiteSpace(desc.RequiredViewPermission))
                    relevantActionCodes.Add(desc.RequiredViewPermission);
                if (!string.IsNullOrWhiteSpace(actionPerm))
                    relevantActionCodes.Add(actionPerm);
            }

            foreach (var action in relevantActionCodes)
            {
                var grantsForAction = _currentUser
                    .BoundGrants.Where(g =>
                        g.ActionCode.Equals(action, StringComparison.OrdinalIgnoreCase)
                        && (
                            !g.Provenance.ExpiresAtUtc.HasValue
                            || g.Provenance.ExpiresAtUtc.Value > now
                        )
                        && g.TenantBinding.MatchesTenant(tenantId)
                    )
                    .ToList();

                if (
                    grantsForAction.Count > 0
                    && !grantsForAction.Any(g =>
                        g.RecordScope == RecordScopeKind.TenantAll
                        && g.OrgConstraints.IsUnrestricted
                        && g.ResourceConstraints.IsUnrestricted
                    )
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private Result ValidateCallerRecordScopeAndGrantClearance(
        DataTransferActorSnapshot creatorSnapshot,
        IReadOnlyList<(
            DataExchangeEntityDescriptor Descriptor,
            string ActionPermission
        )> verifiedDescriptors,
        Guid tenantId
    )
    {
        var now = DateTime.UtcNow;
        var actionCodesToCheck = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "datatransfer.jobs.view",
        };
        foreach (var (desc, actionPerm) in verifiedDescriptors)
        {
            if (!string.IsNullOrWhiteSpace(desc.RequiredViewPermission))
                actionCodesToCheck.Add(desc.RequiredViewPermission);
            if (!string.IsNullOrWhiteSpace(actionPerm))
                actionCodesToCheck.Add(actionPerm);
        }

        foreach (var (desc, actionPerm) in verifiedDescriptors)
        {
            foreach (var perm in new[] { desc.RequiredViewPermission, actionPerm })
            {
                if (string.IsNullOrWhiteSpace(perm))
                    continue;

                var keys = BuildPermissionLookupKeys(perm, desc, tenantId);
                var creatorScope = ResolveEffectiveRecordScope(
                    creatorSnapshot.PermissionRecordScopes,
                    creatorSnapshot.PermissionScopes,
                    creatorSnapshot.BoundGrants,
                    perm,
                    keys,
                    tenantId,
                    now
                );
                var callerScope = ResolveEffectiveRecordScope(
                    _currentUser.PermissionRecordScopes,
                    _currentUser.PermissionScopes,
                    _currentUser.BoundGrants,
                    perm,
                    keys,
                    tenantId,
                    now
                );

                if (
                    creatorScope.HasValue
                    && callerScope.HasValue
                    && !BoundGrantEvaluator.ScopeDominates(callerScope.Value, creatorScope.Value)
                )
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Caller record scope is narrower than the scope held when the artifact was created."
                        )
                    );
                }

                if (
                    !creatorScope.HasValue
                    && callerScope.HasValue
                    && callerScope.Value != RecordScopeKind.TenantAll
                )
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Caller record scope is narrower than the scope held when the artifact was created."
                        )
                    );
                }
            }
        }

        if (creatorSnapshot.BoundGrants is { Count: > 0 })
        {
            foreach (
                var creatorGrant in creatorSnapshot.BoundGrants.Where(g =>
                    actionCodesToCheck.Contains(g.ActionCode)
                    && g.TenantBinding.MatchesTenant(tenantId)
                )
            )
            {
                var callerGrants = _currentUser
                    .BoundGrants?.Where(g =>
                        g.ActionCode.Equals(
                            creatorGrant.ActionCode,
                            StringComparison.OrdinalIgnoreCase
                        )
                        && (
                            !g.Provenance.ExpiresAtUtc.HasValue
                            || g.Provenance.ExpiresAtUtc.Value > now
                        )
                        && g.TenantBinding.MatchesTenant(tenantId)
                    )
                    .ToList()
                    ?? [];

                var covered = callerGrants.Any(callerGrant =>
                    BoundGrantEvaluator.ScopeDominates(
                        callerGrant.RecordScope,
                        creatorGrant.RecordScope
                    )
                    && callerGrant.OrgConstraints.IsSupersetOf(creatorGrant.OrgConstraints)
                    && callerGrant.ResourceConstraints.IsSupersetOf(
                        creatorGrant.ResourceConstraints
                    )
                );

                if (!covered)
                {
                    return Result.Failure(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            "Caller organizational or record-scope grants are narrower than when the artifact was created."
                        )
                    );
                }
            }
        }

        return Result.Success();
    }

    private static HashSet<string> BuildCandidateScopeKeys(
        IReadOnlyList<(
            DataExchangeEntityDescriptor Descriptor,
            string ActionPermission
        )> verifiedDescriptors
    )
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "datatransfer.jobs",
            "datatransfer.jobs.view",
            "datatransfer",
        };
        foreach (var (desc, actionPerm) in verifiedDescriptors)
        {
            if (!string.IsNullOrWhiteSpace(desc.EntityKey))
                candidates.Add(desc.EntityKey);
            if (!string.IsNullOrWhiteSpace(desc.RequiredViewPermission))
                candidates.Add(desc.RequiredViewPermission);
            if (!string.IsNullOrWhiteSpace(actionPerm))
                candidates.Add(actionPerm);
        }

        return candidates;
    }

    private static HashSet<string> BuildNormalizedCandidates(HashSet<string> candidates)
    {
        var normalized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
        {
            normalized.Add(c);
            var norm = PermissionResourceNormalizer.ExtractResource(c);
            if (!string.IsNullOrEmpty(norm))
                normalized.Add(norm);
        }

        return normalized;
    }

    private static bool HasRestrictedRecordScope(
        IReadOnlyDictionary<string, string>? scopes,
        HashSet<string> normalizedCandidates
    )
    {
        if (scopes is null || scopes.Count == 0)
            return false;

        foreach (var (key, value) in scopes)
        {
            var normalizedKey = PermissionResourceNormalizer.ExtractResource(key);
            if (
                !normalizedCandidates.Contains(key)
                && (
                    string.IsNullOrEmpty(normalizedKey)
                    || !normalizedCandidates.Contains(normalizedKey)
                )
            )
            {
                continue;
            }

            if (RecordScopeNames.TryParse(value, out var kind) && kind != RecordScopeKind.TenantAll)
                return true;
        }

        return false;
    }

    private List<string> BuildPermissionLookupKeys(
        string permission,
        DataExchangeEntityDescriptor desc,
        Guid tenantId
    )
    {
        _ = tenantId;
        var keys = new List<string> { permission };
        var norm = PermissionResourceNormalizer.ExtractResource(permission);
        if (!string.IsNullOrEmpty(norm))
            keys.Add(norm);
        var resolvedResource = ResolvePermissionResource(desc);
        if (!string.IsNullOrWhiteSpace(resolvedResource))
            keys.Add(resolvedResource);
        if (!string.IsNullOrWhiteSpace(desc.EntityKey))
            keys.Add(desc.EntityKey);
        keys.Add("datatransfer.jobs.view");
        keys.Add("datatransfer.jobs");
        keys.Add("datatransfer");
        return keys;
    }

    private static RecordScopeKind? ResolveEffectiveRecordScope(
        IReadOnlyDictionary<string, string>? recordScopes,
        IReadOnlyDictionary<string, string>? permissionScopes,
        IReadOnlyList<BoundGrant>? boundGrants,
        string permission,
        List<string> lookupKeys,
        Guid tenantId,
        DateTime now
    )
    {
        RecordScopeKind? mapScope = null;
        foreach (var dict in new[] { recordScopes, permissionScopes })
        {
            if (dict is null || dict.Count == 0)
                continue;

            foreach (var key in lookupKeys)
            {
                if (
                    dict.TryGetValue(key, out var raw)
                    && RecordScopeNames.TryParse(raw, out var parsed)
                )
                {
                    mapScope = mapScope.HasValue
                        ? (
                            BoundGrantEvaluator.ScopeDominates(mapScope.Value, parsed)
                                ? parsed
                                : mapScope.Value
                        )
                        : parsed;
                    break;
                }
            }
        }

        RecordScopeKind? grantScope = null;
        if (boundGrants is { Count: > 0 })
        {
            var matching = boundGrants
                .Where(g =>
                    g.ActionCode.Equals(permission, StringComparison.OrdinalIgnoreCase)
                    && (
                        !g.Provenance.ExpiresAtUtc.HasValue || g.Provenance.ExpiresAtUtc.Value > now
                    )
                    && g.TenantBinding.MatchesTenant(tenantId)
                )
                .ToList();

            if (matching.Count > 0)
            {
                // Broadest grant among the matching DNF grants, avoiding unrelated narrow grants blocking a wider one.
                grantScope = matching.Any(g => g.RecordScope == RecordScopeKind.TenantAll)
                    ? RecordScopeKind.TenantAll
                    : matching[0].RecordScope;
                foreach (var g in matching.Skip(1))
                {
                    if (BoundGrantEvaluator.ScopeDominates(g.RecordScope, grantScope.Value))
                        grantScope = g.RecordScope;
                }
            }
        }

        if (mapScope.HasValue && grantScope.HasValue)
        {
            return BoundGrantEvaluator.ScopeDominates(mapScope.Value, grantScope.Value)
                ? grantScope.Value
                : mapScope.Value;
        }

        return grantScope ?? mapScope;
    }

    private static DataTransferActorSnapshot? TryParseSnapshot(string? actorSnapshotJson)
    {
        if (string.IsNullOrWhiteSpace(actorSnapshotJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<DataTransferActorSnapshot>(
                actorSnapshotJson,
                JsonOpts
            );
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
