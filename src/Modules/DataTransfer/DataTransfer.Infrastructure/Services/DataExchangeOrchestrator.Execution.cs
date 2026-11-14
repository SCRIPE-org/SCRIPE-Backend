using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Mapping;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Chunked import execution, topological multi-sheet cascade deferral, 2-pass self-FK resolution,
/// rejected workbook generation, and background worker lifecycle for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task<(
        DataExchangeExecuteImportResponseDto Result,
        IReadOnlyList<DataExchangeGeneratedCredential>? EphemeralCredentials
    )> ExecuteJobCoreAsync(DataTransferJob job, CancellationToken ct)
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);
            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
            return (BuildJobResult(job, 0), null);
        }

        if (
            !await TrySaveJobMutationAsync(
                job,
                j =>
                {
                    j.Status = DataTransferJobStatus.Running;
                    j.StartedAtUtc = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: null,
                ct
            )
        )
        {
            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
            return (BuildJobResult(job, 0), null);
        }

        var runCt = _cancellationRegistry is not null
            ? _cancellationRegistry.RegisterJob(job.Id, ct)
            : ct;

        try
        {
            await using var sourceStream = await _blobStorage.DownloadAsync(BlobContainer, job.SourceBlobKey!, ct);
            if (sourceStream is null)
            {
                await SaveFailedJobSafeAsync(job, "Source upload blob missing or expired.", ct);
                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, ct);
                return (BuildJobResult(job, 0), null);
            }

            using var ms = new MemoryStream();
            await sourceStream.CopyToAsync(ms, ct);
            ms.Position = 0;

            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveCancelledJobSafeAsync(job, "Cancelled by user before processing started.", CancellationToken.None);
                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, CancellationToken.None);
                return (BuildJobResult(job, 0), null);
            }

        var sheetSpecs = !string.IsNullOrWhiteSpace(job.SheetMappingsJson)
            ? JsonSerializer.Deserialize<List<DataExchangeSheetMappingInputDto>>(job.SheetMappingsJson, JsonOpts) ?? []
            : [];

        var onboardingMode = Enum.TryParse<DataExchangeIdentityOnboardingMode>(job.OnboardingMode, true, out var om)
            ? om
            : DataExchangeIdentityOnboardingMode.StagedPendingInvite;

        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in sheetSpecs)
        {
            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, ResolveProviderOrThrow(spec.EntityKey), ct);
            descriptors[spec.EntityKey] = desc;
        }

        var orderedSpecs = DataExchangeMappingHelper.TopologicalSortSheets(sheetSpecs, s => s.EntityKey, descriptors);

        var sessionResolvedKeys = new Dictionary<(string EntityKey, string Key), Guid>(SessionEntityKeyComparer.Instance);
        var failedKeysByEntity = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var rejectedSheets = new List<RejectedWorkbookSheetSpec>();
        var allCredentials = new List<DataExchangeGeneratedCredential>();
        var newLegacyMaps = new List<ExternalLegacyKeyMap>();

        var totalCreated = 0;
        var quotaResourceCreated = 0;
        var totalUpdated = 0;
        var totalCommitted = 0;
        var totalRejected = 0;
        var totalCascadeDeferred = 0;
        var totalRowsProcessed = 0;
        var totalProcessedRows = 0;
        var cancelled = false;

        using var bulkAudit = BulkAuditScope.Begin();

        foreach (var spec in orderedSpecs)
        {
            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                cancelled = true;
                break;
            }

            var provider = ResolveProviderOrThrow(spec.EntityKey);
            var desc = descriptors[spec.EntityKey];
            var colsByKey = desc.Columns.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
            var permissionResource = ResolvePermissionResource(desc);
            var mappedFieldKeys = spec.Mappings
                .Where(m => !string.IsNullOrWhiteSpace(m.TargetFieldKey))
                .Select(m => m.TargetFieldKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var mappedCfKeys = mappedFieldKeys
                .Where(k => k.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var naturalKeyCol = desc.Columns.FirstOrDefault(c => c.IsNaturalKey);
            var parentLookupCols = desc.Columns
                .Where(c =>
                    c.DataType == DataExchangeColumnType.Lookup
                    && !string.IsNullOrWhiteSpace(c.LookupEntityKey)
                    && mappedFieldKeys.Contains(c.Key)
                    && desc.ParentEntityKeys.Contains(c.LookupEntityKey, StringComparer.OrdinalIgnoreCase)
                )
                .ToList();
            var selfFkCols = desc.Columns
                .Where(c =>
                    c.DataType == DataExchangeColumnType.Lookup
                    && string.Equals(c.LookupEntityKey, desc.EntityKey, StringComparison.OrdinalIgnoreCase)
                    && mappedFieldKeys.Contains(c.Key)
                )
                .ToList();

            ms.Position = 0;
            var rawRows = new List<SpreadsheetRow>();
            await foreach (var row in _streamEngine.ReadRowsAsync(ms, $"job.{job.FileFormat}", job.IsMultiSheet ? spec.SheetName : null, ct))
            {
                rawRows.Add(row);
            }

            totalRowsProcessed += rawRows.Count;
            var headers = rawRows.Count > 0
                ? rawRows[0].Cells.Keys.Where(h => !SpreadsheetValueNormalizer.IsDiagnosticHeader(h)).ToList()
                : spec.Mappings.Select(m => m.SourceColumnHeader).Distinct().ToList();

            // Collect all declared self-keys in sheet for 2-pass self-FK detection
            var inSheetSelfKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selfFkCols.Count > 0)
            {
                foreach (var r in rawRows)
                {
                    var tmpErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                        r.SheetName, r.RowNumber, r.Cells, spec.Mappings, colsByKey, spec.Mode, out var vals);
                    if (tmpErrs.Count > 0)
                        continue;
                    if (vals.TryGetValue("ExternalKey", out var ek) && !string.IsNullOrWhiteSpace(ek))
                        inSheetSelfKeys.Add(ek.Trim());
                    var nk = naturalKeyCol is not null && vals.TryGetValue(naturalKeyCol.Key, out var nv) ? nv : null;
                    if (!string.IsNullOrWhiteSpace(nk))
                        inSheetSelfKeys.Add(nk.Trim());
                    foreach (var sec in ExtractSecondaryLookupKeys(desc, vals, nk))
                        inSheetSelfKeys.Add(sec);
                }
            }

            var sheetRejectedRows = new List<RejectedWorkbookRow>();
            var pass2SelfFkPayloads = new List<(DataExchangeRowPayload Payload, IReadOnlyDictionary<string, string?> RawCells)>();

            var execContext = new DataExchangeExecutionContext(
                TenantId: tenantId,
                ActorUserId: _currentUser.Id ?? Guid.Empty,
                JobId: job.Id,
                Mode: spec.Mode,
                MappedFields: mappedFieldKeys,
                OnboardingMode: onboardingMode,
                AllowCreateMissingLookups: job.AllowCreateMissingLookups,
                TimeZoneId: job.TimeZoneId,
                CancellationToken: runCt
            );

            try
            {
                foreach (var chunkRaw in rawRows.Chunk(ChunkSize))
                {
                    if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
                    {
                        cancelled = true;
                        break;
                    }
                var chunkPayloads = new List<DataExchangeRowPayload>();
                var rawByRowNumber = new Dictionary<int, IReadOnlyDictionary<string, string?>>();
                var parentRefByRowNumber = new Dictionary<int, string?>();

                foreach (var row in chunkRaw)
                {
                    rawByRowNumber[row.RowNumber] = row.Cells;
                    var rowErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                        row.SheetName,
                        row.RowNumber,
                        row.Cells,
                        spec.Mappings,
                        colsByKey,
                        spec.Mode,
                        out var normalizedValues
                    );

                    normalizedValues.TryGetValue("ExternalKey", out var extKey);
                    var natKey = naturalKeyCol is not null && normalizedValues.TryGetValue(naturalKeyCol.Key, out var nv)
                        ? nv
                        : null;
                    var secKeys = ExtractSecondaryLookupKeys(desc, normalizedValues, natKey);

                    if (rowErrs.Count > 0)
                    {
                        var firstErr = rowErrs[0];
                        sheetRejectedRows.Add(
                            new RejectedWorkbookRow(row.RowNumber, firstErr.ErrorCode, firstErr.ColumnKey, firstErr.ErrorMessage, null, row.Cells)
                        );
                        RecordFailedKeys(failedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                        RecordRawFailedKeyFallbacks(failedKeysByEntity, desc.EntityKey, naturalKeyCol, spec.Mappings, row.Cells);
                        continue;
                    }

                    // Multi-sheet topological cascade check: if parent failed earlier in this workbook, defer child cleanly
                    string? failedParentRef = null;
                    foreach (var pCol in parentLookupCols)
                    {
                        if (
                            pCol.LookupEntityKey is not null
                            && !string.Equals(pCol.LookupEntityKey, desc.EntityKey, StringComparison.OrdinalIgnoreCase)
                            && normalizedValues.TryGetValue(pCol.Key, out var parentVal)
                            && !string.IsNullOrWhiteSpace(parentVal)
                            && failedKeysByEntity.TryGetValue(pCol.LookupEntityKey, out var failedSet)
                            && failedSet.Contains(parentVal.Trim())
                        )
                        {
                            failedParentRef = $"{pCol.LookupEntityKey}:{parentVal.Trim()}";
                            break;
                        }
                    }

                    if (failedParentRef is not null)
                    {
                        totalCascadeDeferred++;
                        sheetRejectedRows.Add(
                            new RejectedWorkbookRow(
                                row.RowNumber,
                                "PARENT_ROW_FAILED",
                                parentLookupCols[0].Key,
                                $"Deferred because referenced parent ({failedParentRef}) failed validation or commit.",
                                failedParentRef,
                                row.Cells
                            )
                        );
                        RecordFailedKeys(failedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                        continue;
                    }

                    // Handle 2-pass self-FK if row points to an in-sheet parent whose ID isn't created yet
                    var selfDeferredCols = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                    foreach (var sCol in selfFkCols)
                    {
                        if (
                            normalizedValues.TryGetValue(sCol.Key, out var selfTargetVal)
                            && !string.IsNullOrWhiteSpace(selfTargetVal)
                            && inSheetSelfKeys.Contains(selfTargetVal.Trim())
                            && !sessionResolvedKeys.ContainsKey((desc.EntityKey, selfTargetVal.Trim()))
                        )
                        {
                            selfDeferredCols[sCol.Key] = selfTargetVal;
                            normalizedValues.Remove(sCol.Key);
                        }
                    }

                    var payload = new DataExchangeRowPayload(
                        row.SheetName,
                        row.RowNumber,
                        extKey,
                        normalizedValues,
                        new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    );

                    var domainErrs = await provider.ValidateRowAsync(payload, execContext);
                    if (domainErrs.Count > 0)
                    {
                        var firstErr = domainErrs[0];
                        sheetRejectedRows.Add(
                            new RejectedWorkbookRow(row.RowNumber, firstErr.ErrorCode, firstErr.ColumnKey, firstErr.ErrorMessage, null, row.Cells)
                        );
                        RecordFailedKeys(failedKeysByEntity, desc.EntityKey, extKey, natKey, secKeys);
                        continue;
                    }

                    if (selfDeferredCols.Count > 0)
                    {
                        var restoredValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                        if (!string.IsNullOrWhiteSpace(extKey))
                            restoredValues["ExternalKey"] = extKey;
                        if (naturalKeyCol is not null && !string.IsNullOrWhiteSpace(natKey))
                            restoredValues[naturalKeyCol.Key] = natKey;
                        foreach (var kv in selfDeferredCols)
                            restoredValues[kv.Key] = kv.Value;

                        pass2SelfFkPayloads.Add((
                            payload with { Values = restoredValues, ResolvedLookups = new(StringComparer.OrdinalIgnoreCase) },
                            row.Cells
                        ));
                    }

                    chunkPayloads.Add(payload);
                }

                if (chunkPayloads.Count == 0)
                {
                    totalProcessedRows += chunkRaw.Length;
                    if (
                        !await TrySaveChunkProgressAsync(
                            job,
                            totalRowsProcessed,
                            totalProcessedRows,
                            totalCommitted,
                            totalCreated,
                            totalUpdated,
                            totalRejected + sheetRejectedRows.Count,
                            ct
                        )
                    )
                    {
                        cancelled = true;
                        break;
                    }
                    continue;
                }

                // Batch-resolve cross-module & legacy lookup keys for this chunk
                await ResolveChunkLookupsAsync(tenantId, desc, chunkPayloads, sessionResolvedKeys, ct);

                // Validate Custom Fields batch BEFORE committing entity rows
                if (mappedCfKeys.Count > 0)
                {
                    var cfValidationErrs = await _customFieldBridge.ValidateBatchAsync(
                        desc.EntityKey,
                        permissionResource,
                        mappedCfKeys,
                        chunkPayloads.Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values)).ToList(),
                        ct
                    );
                    if (cfValidationErrs.Count > 0)
                    {
                        var badMap = cfValidationErrs.GroupBy(e => e.RowNumber).ToDictionary(g => g.Key, g => g.First());
                        var filteredPayloads = new List<DataExchangeRowPayload>(chunkPayloads.Count);
                        foreach (var p in chunkPayloads)
                        {
                            if (badMap.TryGetValue(p.RowNumber, out var cfErr))
                            {
                                sheetRejectedRows.Add(
                                    new RejectedWorkbookRow(p.RowNumber, cfErr.ErrorCode, cfErr.ColumnKey, cfErr.ErrorMessage, null, rawByRowNumber[p.RowNumber])
                                );
                                var nk = naturalKeyCol is not null && p.Values.TryGetValue(naturalKeyCol.Key, out var nkv) ? nkv : null;
                                var secs = ExtractSecondaryLookupKeys(desc, p.Values, nk);
                                RecordFailedKeys(failedKeysByEntity, desc.EntityKey, p.ExternalKey, nk, secs);
                            }
                            else
                            {
                                filteredPayloads.Add(p);
                            }
                        }
                        chunkPayloads = filteredPayloads;
                    }
                }

                if (chunkPayloads.Count == 0)
                {
                    totalProcessedRows += chunkRaw.Length;
                    if (
                        !await TrySaveChunkProgressAsync(
                            job,
                            totalRowsProcessed,
                            totalProcessedRows,
                            totalCommitted,
                            totalCreated,
                            totalUpdated,
                            totalRejected + sheetRejectedRows.Count,
                            ct
                        )
                    )
                    {
                        cancelled = true;
                        break;
                    }
                    continue;
                }

                var chunkResult = await provider.ExecuteChunkAsync(chunkPayloads, execContext);
                if (
                    onboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
                    && chunkResult.EphemeralCredentials is { Count: > 0 }
                )
                {
                    allCredentials.AddRange(chunkResult.EphemeralCredentials);
                }

                var cfPatchInputs = new List<CustomFieldBatchRowInput>();
                var payloadByRow = chunkPayloads.ToDictionary(p => p.RowNumber);

                foreach (var outcome in chunkResult.Outcomes)
                {
                    payloadByRow.TryGetValue(outcome.RowNumber, out var p);
                    var nk = p is not null && naturalKeyCol is not null && p.Values.TryGetValue(naturalKeyCol.Key, out var nkv)
                        ? nkv
                        : null;

                    if (!outcome.Success || !outcome.EntityId.HasValue)
                    {
                        sheetRejectedRows.Add(
                            new RejectedWorkbookRow(
                                outcome.RowNumber,
                                outcome.ErrorCode ?? "COMMIT_FAILED",
                                outcome.ErrorColumn ?? "*",
                                outcome.ErrorMessage ?? "Row failed to commit.",
                                parentRefByRowNumber.GetValueOrDefault(outcome.RowNumber),
                                rawByRowNumber[outcome.RowNumber]
                            )
                        );
                        var rejSecKeys = p is not null ? ExtractSecondaryLookupKeys(desc, p.Values, nk) : [];
                        RecordFailedKeys(failedKeysByEntity, desc.EntityKey, outcome.ExternalKey ?? p?.ExternalKey, nk, rejSecKeys);
                        continue;
                    }

                    totalCommitted++;
                    if (outcome.WasCreated)
                    {
                        totalCreated++;
                        if (
                            !string.IsNullOrWhiteSpace(job.QuotaResourceType)
                            && string.Equals(desc.QuotaResourceType, job.QuotaResourceType, StringComparison.OrdinalIgnoreCase)
                        )
                        {
                            quotaResourceCreated++;
                        }
                    }
                    else
                    {
                        totalUpdated++;
                    }

                    var entityId = outcome.EntityId.Value;
                    var ext = outcome.ExternalKey ?? p?.ExternalKey;
                    var secResolved = p is not null ? ExtractSecondaryLookupKeys(desc, p.Values, nk) : [];
                    if (!string.IsNullOrWhiteSpace(ext))
                    {
                        var cleanExt = ext.Trim();
                        sessionResolvedKeys[(desc.EntityKey, cleanExt)] = entityId;
                        newLegacyMaps.Add(
                            new ExternalLegacyKeyMap
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tenantId,
                                EntityKey = desc.EntityKey,
                                ExternalKey = cleanExt,
                                InternalEntityId = entityId,
                                JobId = job.Id,
                            }
                        );
                    }
                    if (!string.IsNullOrWhiteSpace(nk))
                        sessionResolvedKeys[(desc.EntityKey, nk.Trim())] = entityId;
                    foreach (var sec in secResolved)
                        sessionResolvedKeys.TryAdd((desc.EntityKey, sec), entityId);

                    if (mappedCfKeys.Count > 0 && p is not null)
                        cfPatchInputs.Add(new CustomFieldBatchRowInput(outcome.RowNumber, entityId, p.Values));
                }

                if (cfPatchInputs.Count > 0)
                {
                    await _customFieldBridge.ApplyBatchPatchAsync(
                        desc.EntityKey,
                        permissionResource,
                        mappedCfKeys,
                        cfPatchInputs,
                        ct
                    );
                }

                totalProcessedRows += chunkRaw.Length;
                if (
                    !await TrySaveChunkProgressAsync(
                        job,
                        totalRowsProcessed,
                        totalProcessedRows,
                        totalCommitted,
                        totalCreated,
                        totalUpdated,
                        totalRejected + sheetRejectedRows.Count,
                        ct
                    )
                )
                {
                    cancelled = true;
                    break;
                }
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                cancelled = true;
            }

            // Pass 2 Self-FK update pass (writes self-parent references cleanly after all committed rows exist)
            if (pass2SelfFkPayloads.Count > 0)
            {
                var pass2Fields = selfFkCols.Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (naturalKeyCol is not null)
                    pass2Fields.Add(naturalKeyCol.Key);
                pass2Fields.Add("ExternalKey");

                var pass2Context = execContext with
                {
                    Mode = DataExchangeImportMode.Update,
                    MappedFields = pass2Fields,
                    CancellationToken = ct,
                };

                foreach (var p2Chunk in pass2SelfFkPayloads.Chunk(ChunkSize))
                {
                    var payloads = p2Chunk.Select(x => x.Payload).ToList();
                    await ResolveChunkLookupsAsync(tenantId, desc, payloads, sessionResolvedKeys, ct);
                    await provider.ExecuteChunkAsync(payloads, pass2Context);
                }
            }

            if (sheetRejectedRows.Count > 0)
            {
                totalRejected += sheetRejectedRows.Count;
                rejectedSheets.Add(
                    new RejectedWorkbookSheetSpec(spec.SheetName, spec.EntityKey, headers, sheetRejectedRows)
                );
            }

            if (cancelled)
                break;
        }

        // Persist newly learned ExternalLegacyKeyMaps (idempotent upsert per tenant+entity+extKey)
        if (newLegacyMaps.Count > 0)
        {
            await PersistExternalLegacyKeyMapsAsync(tenantId, newLegacyMaps, ct);
        }

        string? rejectedBlobKey = job.RejectedBlobKey;
        if (rejectedSheets.Count > 0)
        {
            using var rejMs = new MemoryStream();
            await _streamEngine.WriteRejectedWorkbookAsync(rejMs, rejectedSheets, ct);
            rejMs.Position = 0;
            rejectedBlobKey = $"rejected/{tenantId:N}/{job.Id:N}.xlsx";
            await _blobStorage.UploadAsync(BlobContainer, rejectedBlobKey, rejMs, FormatToContentType(SpreadsheetFormat.Xlsx), ct);
        }

        var terminalStatus = cancelled
            ? DataTransferJobStatus.Cancelled
            : totalRejected == 0
                ? DataTransferJobStatus.Completed
                : totalCommitted > 0
                    ? DataTransferJobStatus.CompletedWithErrors
                    : DataTransferJobStatus.Failed;

        var terminalSummary = cancelled
            ? $"Job cancelled by user after {totalProcessedRows} processed row(s) ({totalCommitted} committed, {totalCreated} created, {totalUpdated} updated)."
            : totalRejected > 0
                ? $"{totalCommitted} row(s) committed ({totalCreated} created, {totalUpdated} updated); {totalRejected} row(s) rejected."
                : job.ErrorSummary;

        var finalSaved = await TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.RejectedBlobKey = rejectedBlobKey;
                j.TotalRows = Math.Max(j.TotalRows, totalRowsProcessed);
                j.ProcessedRows = totalProcessedRows;
                j.CommittedRows = totalCommitted;
                j.CreatedRows = totalCreated;
                j.UpdatedRows = totalUpdated;
                j.RejectedRows = totalRejected;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.Status = terminalStatus;
                j.ErrorSummary = terminalSummary;
            },
            applyOnConcurrentCancel: j =>
            {
                j.RejectedBlobKey = rejectedBlobKey;
                j.TotalRows = Math.Max(j.TotalRows, totalRowsProcessed);
                j.ProcessedRows = totalProcessedRows;
                j.CommittedRows = totalCommitted;
                j.CreatedRows = totalCreated;
                j.UpdatedRows = totalUpdated;
                j.RejectedRows = totalRejected;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary =
                    $"Job cancelled by user after {totalProcessedRows} processed row(s) ({totalCommitted} committed, {totalCreated} created, {totalUpdated} updated).";
            },
            cancelled ? CancellationToken.None : ct
        );
        if (!finalSaved)
            cancelled = true;

        if (job.QuotaLeaseId.HasValue)
            await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, quotaResourceCreated, ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_IMPORT",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    JobId = job.Id,
                    EntityKey = job.EntityKey,
                    IsMultiSheet = job.IsMultiSheet,
                    TotalRows = totalRowsProcessed,
                    CreatedRows = totalCreated,
                    UpdatedRows = totalUpdated,
                    RejectedRows = totalRejected,
                    OnboardingMode = job.OnboardingMode,
                }
            ),
            ct
        );

        if (_notificationService is not null && (!job.IsMultiSheet || totalRowsProcessed > SyncRowThreshold))
        {
            try
            {
                string primaryDisplayName;
                if (descriptors.TryGetValue(job.EntityKey, out var primaryDesc))
                {
                    primaryDisplayName = primaryDesc.DisplayNameEn;
                }
                else if (TryResolveProvider(job.EntityKey, out var fallbackProvider))
                {
                    var fallbackDesc = await fallbackProvider.GetDescriptorAsync(tenantId, CancellationToken.None);
                    primaryDisplayName = fallbackDesc.DisplayNameEn;
                }
                else if (orderedSpecs.Count > 0 && descriptors.TryGetValue(orderedSpecs[0].EntityKey, out var firstDesc))
                {
                    primaryDisplayName = firstDesc.DisplayNameEn;
                }
                else
                {
                    primaryDisplayName = job.EntityKey;
                }

                await _notificationService.SendAsync(
                    title: $"Data Exchange {job.Status}: {primaryDisplayName}",
                    body: $"Committed {totalCommitted} row(s) ({totalCreated} new, {totalUpdated} updated), rejected {totalRejected} row(s).",
                    type: cancelled || totalRejected > 0 ? Core.Domain.Enums.NotificationType.Warning : Core.Domain.Enums.NotificationType.Success,
                    target: Core.Domain.Enums.NotificationTarget.User,
                    userId: _currentUser.Id,
                    tenantId: tenantId,
                    category: Core.Domain.Enums.NotificationCategory.System,
                    actionUrl: "/admin/data-exchange",
                    ct: cancelled ? CancellationToken.None : ct
                );
            }
            catch
            {
                // Notification delivery should never abort a completed data import commit
            }
        }

        return (
            BuildJobResult(job, totalCascadeDeferred),
            allCredentials.Count > 0 ? allCredentials : null
        );
        }
        finally
        {
            _cancellationRegistry?.UnregisterJob(job.Id);
        }
    }

    private async Task ExecuteExportJobCoreAsync(DataTransferJob job, CancellationToken ct)
    {
        var tenantId = job.TenantId ?? Guid.Empty;
        if (job.Status == DataTransferJobStatus.Cancelled || ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Export job cancelled by user.", CancellationToken.None);
            return;
        }

        var request = !string.IsNullOrWhiteSpace(job.MappingJson)
            ? JsonSerializer.Deserialize<DataExchangeExportRequestDto>(job.MappingJson, JsonOpts)
            : null;
        request ??= new DataExchangeExportRequestDto(job.EntityKey, job.FileFormat);

        if (!TryResolveProvider(request.EntityKey, out var provider))
        {
            await SaveFailedJobSafeAsync(job, $"Unknown entity '{request.EntityKey}'.", CancellationToken.None);
            return;
        }

        if (
            !await TrySaveJobMutationAsync(
                job,
                j =>
                {
                    j.Status = DataTransferJobStatus.Running;
                    j.StartedAtUtc = DateTime.UtcNow;
                },
                applyOnConcurrentCancel: null,
                ct
            )
        )
        {
            return;
        }

        var runCt = _cancellationRegistry is not null
            ? _cancellationRegistry.RegisterJob(job.Id, ct)
            : ct;

        try
        {
            var (effectiveDesc, restrictedFields) = await BuildEffectiveDescriptorAsync(tenantId, provider, runCt);
            var fmt = ParseFormat(request.Format);
            var ext = FormatToExtension(fmt);
            var contentType = FormatToContentType(fmt);

            var (artifactBytes, rowCount) = await GenerateExportArtifactAsync(
                tenantId,
                provider,
                effectiveDesc,
                restrictedFields,
                request,
                fmt,
                runCt
            );

            if (await IsCancellationRequestedAsync(job.Id, runCt, ct))
            {
                await SaveCancelledJobSafeAsync(job, "Export job cancelled by user.", CancellationToken.None);
                return;
            }

            var exportBlobKey = $"export/{tenantId:N}/{job.Id:N}.{ext}";
            using var uploadMs = new MemoryStream(artifactBytes);
            await _blobStorage.UploadAsync(BlobContainer, exportBlobKey, uploadMs, contentType, CancellationToken.None);

            if (
                !await TrySaveJobMutationAsync(
                    job,
                    j =>
                    {
                        j.ExportBlobKey = exportBlobKey;
                        j.FileFormat = ext;
                        j.TotalRows = rowCount;
                        j.ProcessedRows = rowCount;
                        j.CommittedRows = rowCount;
                        j.Status = DataTransferJobStatus.Completed;
                        j.CompletedAtUtc = DateTime.UtcNow;
                    },
                    applyOnConcurrentCancel: j =>
                    {
                        j.ErrorSummary ??= "Export job cancelled by user.";
                        j.CompletedAtUtc ??= DateTime.UtcNow;
                    },
                    CancellationToken.None
                )
            )
            {
                return;
            }

            await _auditService.LogSecurityEventAsync(
                "DATA_EXCHANGE_EXPORT",
                JsonSerializer.Serialize(new { TenantId = tenantId, JobId = job.Id, EntityKey = effectiveDesc.EntityKey, Format = ext, Rows = rowCount }),
                CancellationToken.None
            );

            if (_notificationService is not null)
            {
                try
                {
                    await _notificationService.SendAsync(
                        title: $"Export Ready: {effectiveDesc.DisplayNameEn}",
                        body: $"Exported {rowCount} row(s) to {ext.ToUpperInvariant()} and ready for download.",
                        type: Core.Domain.Enums.NotificationType.Success,
                        target: Core.Domain.Enums.NotificationTarget.User,
                        userId: _currentUser.Id,
                        tenantId: tenantId,
                        category: Core.Domain.Enums.NotificationCategory.System,
                        actionUrl: "/admin/data-exchange",
                        ct: CancellationToken.None
                    );
                }
                catch
                {
                    // Notification delivery should never fail a completed background export
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await SaveCancelledJobSafeAsync(job, "Export job cancelled by user.", CancellationToken.None);
        }
        finally
        {
            _cancellationRegistry?.UnregisterJob(job.Id);
        }
    }

    private async Task<bool> IsCancellationRequestedAsync(Guid jobId, CancellationToken runCt, CancellationToken hostCt)
    {
        if (runCt.IsCancellationRequested || hostCt.IsCancellationRequested)
            return true;

        var status = await _db.Jobs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(j => !j.IsDeleted && j.Id == jobId)
            .Select(j => j.Status)
            .FirstOrDefaultAsync(hostCt);

        return status == DataTransferJobStatus.Cancelled;
    }

    private Task<bool> TrySaveChunkProgressAsync(
        DataTransferJob job,
        int totalRowsObserved,
        int processedRows,
        int committedRows,
        int createdRows,
        int updatedRows,
        int rejectedRows,
        CancellationToken ct
    ) =>
        TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.ProcessedRows = processedRows;
                j.CommittedRows = committedRows;
                j.CreatedRows = createdRows;
                j.UpdatedRows = updatedRows;
                j.RejectedRows = rejectedRows;
            },
            applyOnConcurrentCancel: j =>
            {
                j.TotalRows = Math.Max(j.TotalRows, totalRowsObserved);
                j.ProcessedRows = processedRows;
                j.CommittedRows = committedRows;
                j.CreatedRows = createdRows;
                j.UpdatedRows = updatedRows;
                j.RejectedRows = rejectedRows;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary =
                    $"Job cancelled by user after {processedRows} processed row(s) ({committedRows} committed, {createdRows} created, {updatedRows} updated).";
            },
            ct
        );

    private async Task<bool> TrySaveJobMutationAsync(
        DataTransferJob job,
        Action<DataTransferJob> applyMutation,
        Action<DataTransferJob>? applyOnConcurrentCancel,
        CancellationToken ct
    )
    {
        applyMutation(job);
        job.RowVersion = Guid.NewGuid().ToByteArray();

        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            await _db.Entry(job).ReloadAsync(CancellationToken.None);
            if (job.Status == DataTransferJobStatus.Cancelled)
            {
                if (applyOnConcurrentCancel is not null)
                {
                    applyOnConcurrentCancel(job);
                    job.CompletedAtUtc ??= DateTime.UtcNow;
                    job.RowVersion = Guid.NewGuid().ToByteArray();
                    try
                    {
                        await _db.SaveChangesAsync(CancellationToken.None);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        await _db.Entry(job).ReloadAsync(CancellationToken.None);
                    }
                }
                else if (job.CompletedAtUtc is null)
                {
                    job.CompletedAtUtc = DateTime.UtcNow;
                    job.RowVersion = Guid.NewGuid().ToByteArray();
                    try
                    {
                        await _db.SaveChangesAsync(CancellationToken.None);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        await _db.Entry(job).ReloadAsync(CancellationToken.None);
                    }
                }

                return false;
            }

            applyMutation(job);
            job.RowVersion = Guid.NewGuid().ToByteArray();
            await _db.SaveChangesAsync(ct);
            return true;
        }
    }

    private async Task SaveCancelledJobSafeAsync(DataTransferJob job, string defaultSummary, CancellationToken ct) =>
        await TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Cancelled;
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
                j.ErrorSummary ??= defaultSummary;
            },
            ct
        );

    private async Task SaveFailedJobSafeAsync(DataTransferJob job, string errorSummary, CancellationToken ct) =>
        await TrySaveJobMutationAsync(
            job,
            j =>
            {
                j.Status = DataTransferJobStatus.Failed;
                j.ErrorSummary = errorSummary;
                j.CompletedAtUtc = DateTime.UtcNow;
            },
            applyOnConcurrentCancel: j =>
            {
                j.CompletedAtUtc ??= DateTime.UtcNow;
            },
            ct
        );

    private async Task ResolveChunkLookupsAsync(
        Guid tenantId,
        DataExchangeEntityDescriptor desc,
        IReadOnlyList<DataExchangeRowPayload> payloads,
        Dictionary<(string EntityKey, string Key), Guid> sessionResolvedKeys,
        CancellationToken ct
    )
    {
        var lookupCols = desc.Columns
            .Where(c => c.DataType == DataExchangeColumnType.Lookup && !string.IsNullOrWhiteSpace(c.LookupEntityKey))
            .ToList();

        foreach (var col in lookupCols)
        {
            var targetKey = col.LookupEntityKey!;
            var unresolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in payloads)
            {
                if (!p.Values.TryGetValue(col.Key, out var rawLookup) || string.IsNullOrWhiteSpace(rawLookup))
                    continue;

                var trimmedLookup = rawLookup.Trim();
                if (sessionResolvedKeys.TryGetValue((targetKey, trimmedLookup), out var hit))
                    p.ResolvedLookups[col.Key] = hit;
                else
                    unresolved.Add(trimmedLookup);
            }

            if (unresolved.Count == 0)
                continue;

            // Check persistent ExternalLegacyKeyMaps first (case-insensitive across SQL Server, PostgreSQL, Oracle, and InMemory)
            var unresolvedLower = unresolved.Select(k => k.ToLowerInvariant()).Distinct().ToList();
            var extRows = await _db.ExternalLegacyKeyMaps
                .AsNoTracking()
                .Where(m => !m.IsDeleted && m.TenantId == tenantId && m.EntityKey == targetKey && unresolvedLower.Contains(m.ExternalKey.ToLower()))
                .Select(m => new { m.ExternalKey, m.InternalEntityId })
                .ToListAsync(ct);

            var extHits = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in extRows)
            {
                if (!string.IsNullOrWhiteSpace(m.ExternalKey))
                    extHits.TryAdd(m.ExternalKey.Trim(), m.InternalEntityId);
            }

            // Resolve remaining keys through IEntityLookupRegistry in <= 200-key sub-batches
            var remainingForRegistry = unresolved.Where(k => !extHits.ContainsKey(k)).ToList();
            var regHits = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

            if (remainingForRegistry.Count > 0 && _entityTypeRegistry.IsRegistered(targetKey))
            {
                foreach (var batch in remainingForRegistry.Chunk(200))
                {
                    var res = await _entityLookupRegistry.ResolveByNaturalKeysBatchAsync(targetKey, batch, ct);
                    if (res.IsSuccess)
                    {
                        foreach (var kv in res.Value)
                        {
                            if (!string.IsNullOrWhiteSpace(kv.Key))
                                regHits[kv.Key.Trim()] = kv.Value.Id;
                        }
                    }
                }
            }

            foreach (var p in payloads)
            {
                if (p.ResolvedLookups.ContainsKey(col.Key))
                    continue;
                if (!p.Values.TryGetValue(col.Key, out var rawLookup) || string.IsNullOrWhiteSpace(rawLookup))
                    continue;

                var trimmedLookup = rawLookup.Trim();
                if (extHits.TryGetValue(trimmedLookup, out var extId))
                {
                    p.ResolvedLookups[col.Key] = extId;
                    sessionResolvedKeys[(targetKey, trimmedLookup)] = extId;
                }
                else if (regHits.TryGetValue(trimmedLookup, out var regId))
                {
                    p.ResolvedLookups[col.Key] = regId;
                    sessionResolvedKeys[(targetKey, trimmedLookup)] = regId;
                }
            }
        }
    }

    private async Task PersistExternalLegacyKeyMapsAsync(
        Guid tenantId,
        List<ExternalLegacyKeyMap> candidates,
        CancellationToken ct
    )
    {
        var distinct = candidates
            .GroupBy(x => (x.EntityKey.ToLowerInvariant(), x.ExternalKey.ToLowerInvariant()))
            .Select(g => g.Last())
            .ToList();

        foreach (var groupByEntity in distinct.GroupBy(x => x.EntityKey, StringComparer.OrdinalIgnoreCase))
        {
            var keys = groupByEntity.Select(x => x.ExternalKey).ToList();
            var existing = await _db.ExternalLegacyKeyMaps
                .Where(m => !m.IsDeleted && m.TenantId == tenantId && m.EntityKey == groupByEntity.Key && keys.Contains(m.ExternalKey))
                .ToDictionaryAsync(m => m.ExternalKey, StringComparer.OrdinalIgnoreCase, ct);

            foreach (var item in groupByEntity)
            {
                if (existing.TryGetValue(item.ExternalKey, out var found))
                {
                    found.InternalEntityId = item.InternalEntityId;
                    found.JobId = item.JobId;
                }
                else
                {
                    _db.ExternalLegacyKeyMaps.Add(item);
                }
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> StreamMergedExportRowsAsync(
        IEntityDataExchangeProvider provider,
        DataExchangeExportQuery query,
        string entityKey,
        string permissionResource,
        bool includeCustomFields,
        IReadOnlySet<string> restrictedFields,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        var batch = new List<IReadOnlyDictionary<string, string?>>(250);
        await foreach (var row in provider.ExportRowsAsync(query, ct))
        {
            batch.Add(row);
            if (batch.Count >= 250)
            {
                await EnrichCustomFieldsBatchAsync(batch, entityKey, permissionResource, includeCustomFields, restrictedFields, ct);
                foreach (var enriched in batch)
                    yield return enriched;
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await EnrichCustomFieldsBatchAsync(batch, entityKey, permissionResource, includeCustomFields, restrictedFields, ct);
            foreach (var enriched in batch)
                yield return enriched;
        }
    }

    private async Task EnrichCustomFieldsBatchAsync(
        List<IReadOnlyDictionary<string, string?>> batch,
        string entityKey,
        string permissionResource,
        bool includeCustomFields,
        IReadOnlySet<string> restrictedFields,
        CancellationToken ct
    )
    {
        if (!includeCustomFields)
            return;

        var idByRowIndex = new Dictionary<int, Guid>();
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch[i].TryGetValue("Id", out var idStr) && Guid.TryParse(idStr, out var id))
                idByRowIndex[i] = id;
        }

        if (idByRowIndex.Count == 0)
            return;

        var cfValues = await _customFieldBridge.GetExportValuesBatchAsync(
            entityKey,
            permissionResource,
            idByRowIndex.Values.Distinct().ToList(),
            restrictedFields,
            ct
        );

        for (var i = 0; i < batch.Count; i++)
        {
            if (!idByRowIndex.TryGetValue(i, out var ownerId) || !cfValues.TryGetValue(ownerId, out var dict))
                continue;

            var merged = new Dictionary<string, string?>(batch[i], StringComparer.OrdinalIgnoreCase);
            foreach (var kv in dict)
                merged[kv.Key] = kv.Value;
            batch[i] = merged;
        }
    }

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> CountRowsAsync(
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> source,
        RowCountHolder holder,
        [EnumeratorCancellation] CancellationToken ct
    )
    {
        await foreach (var row in source.WithCancellation(ct))
        {
            holder.Count++;
            yield return row;
        }
    }

    private async Task<(DataExchangeEntityDescriptor Descriptor, HashSet<string> RestrictedFields)> BuildEffectiveDescriptorAsync(
        Guid tenantId,
        IEntityDataExchangeProvider provider,
        CancellationToken ct
    )
    {
        var baseDesc = await provider.GetDescriptorAsync(tenantId, ct);
        var permissionResource = ResolvePermissionResource(baseDesc);
        var flsRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(permissionResource, ct);
        var customCols = await _customFieldBridge.GetCustomFieldColumnsAsync(baseDesc.EntityKey, permissionResource, ct);

        var filteredColumns = new List<DataExchangeColumnDescriptor>(baseDesc.Columns.Count + customCols.Count);
        foreach (var col in baseDesc.Columns.Concat(customCols))
        {
            if (DataExchangeSecurityPolicy.IsHardDeniedField(col.Key))
                continue;
            if (flsRestricted.Contains(col.Key))
                continue;

            if (
                DataExchangeSecurityPolicy.IsImportDeniedField(col.Key)
                || col.Key.Equals("Id", StringComparison.OrdinalIgnoreCase)
            )
            {
                filteredColumns.Add(
                    col with
                    {
                        IsRequired = false,
                        IsAutoGenerated = true,
                        IsMappable = false,
                        IsNaturalKey = false,
                        Direction = DataExchangeFieldDirection.ExportOnly,
                    }
                );
                continue;
            }

            filteredColumns.Add(col);
        }

        return (baseDesc with { Columns = filteredColumns }, flsRestricted);
    }

    private async Task<(int EstimatedNew, int EstimatedUpdates)> EstimateNetNewInsertsAsync(
        Guid tenantId,
        DataExchangeEntityDescriptor desc,
        DataExchangeImportMode mode,
        IReadOnlyList<DataExchangeRowPayload> validRows,
        CancellationToken ct
    )
    {
        if (validRows.Count == 0 || mode == DataExchangeImportMode.Update)
            return (0, mode == DataExchangeImportMode.Update ? validRows.Count : 0);

        if (mode == DataExchangeImportMode.Insert)
            return (validRows.Count, 0);

        var matchedRows = new HashSet<int>();

        // 1. Match by ExternalKey against ExternalLegacyKeyMaps
        var extKeys = validRows
            .Select(r => r.ExternalKey)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (extKeys.Count > 0)
        {
            var foundExt = await _db.ExternalLegacyKeyMaps
                .AsNoTracking()
                .Where(m => !m.IsDeleted && m.TenantId == tenantId && m.EntityKey == desc.EntityKey && extKeys.Contains(m.ExternalKey))
                .Select(m => m.ExternalKey)
                .ToListAsync(ct);

            var foundSet = foundExt.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var r in validRows)
            {
                if (!string.IsNullOrWhiteSpace(r.ExternalKey) && foundSet.Contains(r.ExternalKey))
                    matchedRows.Add(r.RowNumber);
            }
        }

        // 2. Match by primary natural key against IEntityLookupRegistry
        var natCol = desc.Columns.FirstOrDefault(c => c.IsNaturalKey);
        if (natCol is not null && _entityTypeRegistry.IsRegistered(desc.EntityKey))
        {
            var unmatchedNatKeys = validRows
                .Where(r => !matchedRows.Contains(r.RowNumber))
                .Select(r => r.Values.TryGetValue(natCol.Key, out var v) ? v : null)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var foundNat = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var batch in unmatchedNatKeys.Chunk(200))
            {
                var res = await _entityLookupRegistry.ResolveByNaturalKeysBatchAsync(desc.EntityKey, batch!, ct);
                if (res.IsSuccess)
                {
                    foreach (var kv in res.Value)
                        foundNat.Add(kv.Key);
                }
            }

            foreach (var r in validRows)
            {
                if (r.Values.TryGetValue(natCol.Key, out var v) && !string.IsNullOrWhiteSpace(v) && foundNat.Contains(v))
                    matchedRows.Add(r.RowNumber);
            }
        }

        var updates = matchedRows.Count;
        var netNew = Math.Max(0, validRows.Count - updates);
        return (netNew, updates);
    }

    private async Task<(bool IsEnforced, int Used, int Reserved, int MaxLimit, int RemainingSlots)> GetEffectiveQuotaSnapshotAsync(
        Guid tenantId,
        DataExchangeEntityDescriptor desc,
        IEntityDataExchangeProvider provider,
        CancellationToken ct
    )
    {
        var enforced = false;
        var used = 0;
        var reserved = 0;
        var maxLimit = -1;
        var remaining = int.MaxValue;

        if (!string.IsNullOrWhiteSpace(desc.QuotaResourceType))
        {
            var snap = await _quotaCounter.GetQuotaStatusAsync(tenantId, desc.QuotaResourceType, ct);
            if (snap.IsEnforced && snap.MaxLimit >= 0)
            {
                enforced = true;
                used = snap.Used;
                reserved = snap.Reserved;
                maxLimit = snap.MaxLimit;
                remaining = snap.RemainingSlots;
            }
        }

        if (!string.IsNullOrWhiteSpace(desc.QuotaFeatureKey))
        {
            var featureLimit = await _featureChecker.GetLimitAsync(tenantId, desc.QuotaFeatureKey, ct);
            if (featureLimit >= 0)
            {
                var liveUsed = await provider.GetCurrentUsageCountAsync(tenantId, ct);
                var featureRemaining = Math.Max(0, featureLimit - liveUsed);
                if (!enforced || featureRemaining < remaining)
                {
                    enforced = true;
                    used = liveUsed;
                    maxLimit = maxLimit >= 0 ? Math.Min(maxLimit, featureLimit) : featureLimit;
                    remaining = featureRemaining;
                }
            }
        }

        return (enforced, used, reserved, maxLimit, enforced ? remaining : -1);
    }

    private async Task<Result> EnsureImportGateAsync(
        Guid tenantId,
        string entityKey,
        DataExchangeImportMode mode,
        bool multiSheet,
        bool requireWriteModes,
        CancellationToken ct
    )
    {
        if (!TryResolveProvider(entityKey, out var provider))
            return Result.Failure(Error.NotFound("DataTransfer.UnknownEntity", $"Unknown entity '{entityKey}'."));

        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct)
        )
        {
            return Result.Failure(Error.Forbidden("FeatureDisabled", "Data Exchange Import is not enabled for this edition."));
        }

        if (multiSheet && !await IsFeatureEnabledAsync(tenantId, "DataTransfer.MultiSheetMigration", ct))
        {
            return Result.Failure(Error.Forbidden("FeatureDisabled", "Multi-Sheet Migration Workbooks are not enabled for this edition."));
        }

        if (multiSheet && !HasPerm("datatransfer.migrations.execute"))
        {
            return Result.Failure(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.migrations.execute."));
        }

        var desc = await provider.GetDescriptorAsync(tenantId, ct);

        if (
            !string.IsNullOrWhiteSpace(desc.RequiredFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeatureKey, ct)
        )
        {
            return Result.Failure(Error.Forbidden("FeatureDisabled", $"Feature '{desc.RequiredFeatureKey}' is not enabled for this tenant."));
        }

        if (
            !string.IsNullOrWhiteSpace(desc.ModuleImportFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, desc.ModuleImportFeatureKey, ct)
        )
        {
            return Result.Failure(Error.Forbidden("FeatureDisabled", $"Bulk import feature '{desc.ModuleImportFeatureKey}' is not enabled for this tenant."));
        }

        if (!HasPerm(desc.RequiredImportPermission))
            return Result.Failure(Error.Forbidden("DataTransfer.Forbidden", $"Missing required import permission '{desc.RequiredImportPermission}'."));

        if (requireWriteModes)
        {
            if (mode is DataExchangeImportMode.Insert or DataExchangeImportMode.Upsert && !HasPerm(desc.RequiredCreatePermission))
                return Result.Failure(Error.Forbidden("DataTransfer.Forbidden", $"Mode '{mode}' requires permission '{desc.RequiredCreatePermission}'."));

            if (mode is DataExchangeImportMode.Update or DataExchangeImportMode.Upsert && !HasPerm(desc.RequiredUpdatePermission))
                return Result.Failure(Error.Forbidden("DataTransfer.Forbidden", $"Mode '{mode}' requires permission '{desc.RequiredUpdatePermission}'."));
        }

        return Result.Success();
    }

    private Guid ResolveTenantIdOrEmpty() => _currentUser.EffectiveTenantId ?? Guid.Empty;

    private bool HasPerm(string permission) =>
        !string.IsNullOrWhiteSpace(permission)
        && (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(permission));

    private async Task<bool> IsFeatureEnabledAsync(Guid tenantId, string featureKey, CancellationToken ct) =>
        _currentUser.IsSystemProtectedAdmin || await _featureChecker.IsEnabledAsync(tenantId, featureKey, ct);

    private string ResolvePermissionResource(DataExchangeEntityDescriptor desc)
    {
        var reg = _entityTypeRegistry.Get(desc.EntityKey);
        if (reg is not null && !string.IsNullOrWhiteSpace(reg.PermissionResource))
            return reg.PermissionResource;

        var idx = desc.RequiredViewPermission.LastIndexOf('.');
        return idx > 0 ? desc.RequiredViewPermission[..idx] : desc.EntityKey;
    }

    private static string ResolveSheetEntityKey(
        string sheetName,
        string fallbackEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptors,
        bool multiSheet
    )
    {
        if (!multiSheet)
            return fallbackEntityKey;

        var normSheet = DataExchangeMappingHelper.NormalizeToken(sheetName);
        if (string.IsNullOrEmpty(normSheet))
            return fallbackEntityKey;

        var singularSheet = SingularizeNormalizedToken(normSheet);
        var fallbackDot = fallbackEntityKey.IndexOf('.');
        var fallbackModule = fallbackDot > 0 ? fallbackEntityKey[..fallbackDot] : string.Empty;

        static bool SameModule(string key, string modulePrefix) =>
            !string.IsNullOrEmpty(modulePrefix)
            && key.StartsWith(modulePrefix + ".", StringComparison.OrdinalIgnoreCase);

        // Pass 1: exact match on full EntityKey, DisplayNameEn, or DisplayNameAr
        foreach (var kv in descriptors)
        {
            if (
                DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn) == normSheet
                || DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameAr) == normSheet
                || DataExchangeMappingHelper.NormalizeToken(kv.Key) == normSheet
            )
            {
                return kv.Key;
            }
        }

        // Pass 2: exact match on EntityKey leaf token (e.g., "Accounts" -> "crm.account", "Activities" -> "crm.activity")
        var leafMatches = descriptors
            .Where(kv =>
            {
                var dot = kv.Key.IndexOf('.');
                var rawLeaf = dot >= 0 ? kv.Key[(dot + 1)..] : kv.Key;
                var normLeaf = DataExchangeMappingHelper.NormalizeToken(rawLeaf);
                return normLeaf == normSheet || SingularizeNormalizedToken(normLeaf) == singularSheet;
            })
            .OrderByDescending(kv => SameModule(kv.Key, fallbackModule))
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (leafMatches.Count > 0)
            return leafMatches[0].Key;

        // Pass 3: substring match on DisplayNameEn (prefer same module as fallback, then longer match)
        var containsMatches = descriptors
            .Where(kv =>
            {
                var normEn = DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn);
                return !string.IsNullOrEmpty(normEn)
                    && (
                        normSheet.Contains(normEn, StringComparison.Ordinal)
                        || (normSheet.Length >= 3 && normEn.Contains(normSheet, StringComparison.Ordinal))
                    );
            })
            .OrderByDescending(kv => SameModule(kv.Key, fallbackModule))
            .ThenByDescending(kv => DataExchangeMappingHelper.NormalizeToken(kv.Value.DisplayNameEn).Length)
            .ToList();

        return containsMatches.Count > 0 ? containsMatches[0].Key : fallbackEntityKey;
    }

    private static string SingularizeNormalizedToken(string token)
    {
        if (token.Length > 4 && token.EndsWith("ies", StringComparison.Ordinal))
            return token[..^3] + "y";
        if (token.Length > 4 && (
            token.EndsWith("ches", StringComparison.Ordinal)
            || token.EndsWith("shes", StringComparison.Ordinal)
            || token.EndsWith("sses", StringComparison.Ordinal)
            || token.EndsWith("xes", StringComparison.Ordinal)
        ))
        {
            return token[..^2];
        }
        if (token.Length > 3 && token.EndsWith('s') && !token.EndsWith("ss", StringComparison.Ordinal))
            return token[..^1];
        return token;
    }

    private static IReadOnlyList<DataExchangeSheetMappingInputDto> NormalizeSheetInputs(
        bool isMultiSheet,
        string entityKey,
        DataExchangeImportMode mode,
        IReadOnlyList<DataExchangeColumnMapping>? singleMappings,
        IReadOnlyList<DataExchangeSheetMappingInputDto>? multiMappings
    )
    {
        if (multiMappings is { Count: > 0 })
            return multiMappings.Where(s => s.Mappings.Count > 0).ToList();

        if (!isMultiSheet && singleMappings is { Count: > 0 })
            return [new DataExchangeSheetMappingInputDto("Data", entityKey, mode, singleMappings)];

        return [];
    }

    private static List<string> ExtractSecondaryLookupKeys(
        DataExchangeEntityDescriptor desc,
        IReadOnlyDictionary<string, string?> values,
        string? primaryNaturalKey
    )
    {
        var results = new List<string>();
        foreach (var col in desc.Columns)
        {
            if (
                col.IsAutoGenerated
                || col.Direction == DataExchangeFieldDirection.ExportOnly
                || col.DataType is not (DataExchangeColumnType.String or DataExchangeColumnType.Email)
                || !IsSecondaryLookupKeyColumn(desc.EntityKey, col.Key)
            )
            {
                continue;
            }

            if (!values.TryGetValue(col.Key, out var raw) || string.IsNullOrWhiteSpace(raw))
                continue;

            var trimmed = raw.Trim();
            if (
                SpreadsheetValueNormalizer.IsNullPlaceholder(trimmed)
                || SpreadsheetValueNormalizer.LooksLikeRawGuid(trimmed)
                || string.Equals(trimmed, primaryNaturalKey?.Trim(), StringComparison.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            results.Add(trimmed);
        }

        return results;
    }

    private static bool IsSecondaryLookupKeyColumn(string entityKey, string columnKey) =>
        columnKey.Trim().ToLowerInvariant() switch
        {
            "title" or "code" or "name" or "fullnameen" or "fullnamear" or "organizationnameen" or "organizationnamear" => true,
            "email" => !string.Equals(entityKey, "crm.account", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

    private static void RecordFailedKeys(
        Dictionary<string, HashSet<string>> failedKeysByEntity,
        string entityKey,
        string? externalKey,
        string? naturalKey,
        IEnumerable<string>? secondaryKeys = null
    )
    {
        if (!failedKeysByEntity.TryGetValue(entityKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            failedKeysByEntity[entityKey] = set;
        }
        if (!string.IsNullOrWhiteSpace(externalKey))
            set.Add(externalKey.Trim());
        if (!string.IsNullOrWhiteSpace(naturalKey))
            set.Add(naturalKey.Trim());
        if (secondaryKeys is not null)
        {
            foreach (var sec in secondaryKeys)
            {
                if (!string.IsNullOrWhiteSpace(sec))
                    set.Add(sec.Trim());
            }
        }
    }

    private static void RecordRawFailedKeyFallbacks(
        Dictionary<string, HashSet<string>> failedKeysByEntity,
        string entityKey,
        DataExchangeColumnDescriptor? naturalKeyCol,
        IReadOnlyList<DataExchangeColumnMapping> mappings,
        IReadOnlyDictionary<string, string?> rawCells
    )
    {
        if (!failedKeysByEntity.TryGetValue(entityKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            failedKeysByEntity[entityKey] = set;
        }

        foreach (var mapping in mappings)
        {
            if (string.IsNullOrWhiteSpace(mapping.TargetFieldKey))
                continue;

            var isIdentifier =
                string.Equals(mapping.TargetFieldKey, "ExternalKey", StringComparison.OrdinalIgnoreCase)
                || (naturalKeyCol is not null && string.Equals(mapping.TargetFieldKey, naturalKeyCol.Key, StringComparison.OrdinalIgnoreCase))
                || IsSecondaryLookupKeyColumn(entityKey, mapping.TargetFieldKey);

            if (!isIdentifier)
                continue;

            if (rawCells.TryGetValue(mapping.SourceColumnHeader, out var rawVal) && !string.IsNullOrWhiteSpace(rawVal))
                set.Add(rawVal.Trim());
        }
    }

    private sealed class SessionEntityKeyComparer : IEqualityComparer<(string EntityKey, string Key)>
    {
        public static readonly SessionEntityKeyComparer Instance = new();

        public bool Equals((string EntityKey, string Key) x, (string EntityKey, string Key) y) =>
            string.Equals(x.EntityKey, y.EntityKey, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string EntityKey, string Key) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.EntityKey ?? string.Empty),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key ?? string.Empty)
            );
    }

    private static SpreadsheetFormat ParseFormat(string? format) =>
        format?.Trim().ToLowerInvariant() switch
        {
            "csv" => SpreadsheetFormat.Csv,
            "tsv" => SpreadsheetFormat.Tsv,
            _ => SpreadsheetFormat.Xlsx,
        };

    private static string FormatToExtension(SpreadsheetFormat fmt) =>
        fmt switch
        {
            SpreadsheetFormat.Csv => "csv",
            SpreadsheetFormat.Tsv => "tsv",
            _ => "xlsx",
        };

    private static string FormatToContentType(SpreadsheetFormat fmt) =>
        fmt switch
        {
            SpreadsheetFormat.Csv => "text/csv; charset=utf-8",
            SpreadsheetFormat.Tsv => "text/tab-separated-values; charset=utf-8",
            _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        };

    private static string BuildStagingBlobKey(Guid tenantId, Guid uploadId, string ext) =>
        $"staging/{tenantId:N}/{uploadId:N}.{ext}";

    private static string MakeSafeSheetName(string title)
    {
        var clean = new string(title.Where(c => c is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':')).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(clean))
            return "Data";
        return clean.Length <= 31 ? clean : clean[..31];
    }

    private DataExchangeSavedPresetDto MapPreset(SavedMappingPreset entity)
    {
        var mappings = string.IsNullOrWhiteSpace(entity.MappingJson)
            ? []
            : JsonSerializer.Deserialize<List<DataExchangeColumnMapping>>(entity.MappingJson, JsonOpts) ?? [];
        var mode = Enum.TryParse<DataExchangeImportMode>(entity.ImportMode, true, out var m)
            ? m
            : DataExchangeImportMode.Upsert;

        return entity.ToPresetDto(mappings, mode);
    }

    private static DataTransferJobDto MapJob(DataTransferJob job) => job.ToJobDto();

    private static DataExchangeExecuteImportResponseDto BuildJobResult(DataTransferJob job, int cascadeDeferredRows) =>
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

    private sealed class RowCountHolder
    {
        public int Count { get; set; }
    }
}
