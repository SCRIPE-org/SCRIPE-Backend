using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Per-sheet import loop, self-referencing foreign key second pass, and execution accumulator
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private sealed class ImportExecutionAccumulator
    {
        public Dictionary<(string EntityKey, string Key), Guid> SessionResolvedKeys { get; } =
            new(SessionEntityKeyComparer.Instance);
        public Dictionary<string, HashSet<string>> FailedKeysByEntity { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, HashSet<string>> SeenExternalKeysBySheet { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, HashSet<string>> SeenNaturalKeysBySheet { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> QuotaResourceCreatedByType { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public List<RejectedWorkbookSheetSpec> RejectedSheets { get; } = [];
        public List<DataExchangeGeneratedCredential> AllCredentials { get; } = [];

        public int TotalCreated { get; set; }
        public int QuotaResourceCreated { get; set; }
        public int TotalUpdated { get; set; }
        public int TotalCommitted { get; set; }
        public int TotalRejected { get; set; }
        public int TotalCascadeDeferred { get; set; }
        public int TotalRowsProcessed { get; set; }
        public int TotalProcessedRows { get; set; }
        public bool Cancelled { get; set; }
    }

    private async Task ExecuteSheetAsync(
        Guid tenantId,
        DataTransferJob job,
        DataExchangeSheetMappingInputDto spec,
        IEntityDataExchangeProvider provider,
        DataExchangeEntityDescriptor desc,
        MemoryStream ms,
        DataExchangeIdentityOnboardingMode onboardingMode,
        ImportExecutionAccumulator state,
        CancellationToken runCt,
        CancellationToken hostCt
    )
    {
        var colsByKey = desc.Columns.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
        var permissionResource = ResolvePermissionResource(desc);
        DataExchangeEntityDescriptor rawDesc;
        using (BeginTenantScopedRls("DataExchangeOrchestrator.GetSheetDescriptor"))
        {
            rawDesc = await provider.GetDescriptorAsync(tenantId, hostCt);
        }
        var flsRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            permissionResource,
            hostCt
        );

        var mappedFieldKeys = spec
            .Mappings.Where(m => !string.IsNullOrWhiteSpace(m.TargetFieldKey))
            .Select(m => m.TargetFieldKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mappedCfKeys = mappedFieldKeys
            .Where(k => k.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var restrictedFieldKeys = new HashSet<string>(
            flsRestricted,
            StringComparer.OrdinalIgnoreCase
        );
        var sensitiveMappedHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var restricted in flsRestricted)
            sensitiveMappedHeaders.Add(restricted);

        foreach (var m in spec.Mappings)
        {
            if (string.IsNullOrWhiteSpace(m.TargetFieldKey))
                continue;

            var isSensitiveTarget =
                m.TargetFieldKey.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                || flsRestricted.Contains(m.TargetFieldKey)
                || DataExchangeSecurityPolicy.IsHardDeniedField(m.TargetFieldKey);

            if (isSensitiveTarget)
            {
                sensitiveMappedHeaders.Add(m.TargetFieldKey.Trim());
                if (!string.IsNullOrWhiteSpace(m.SourceColumnHeader))
                    sensitiveMappedHeaders.Add(m.SourceColumnHeader.Trim());
            }
        }

        foreach (var rawCol in rawDesc.Columns)
        {
            var isSensitiveCol =
                rawCol.Key.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)
                || flsRestricted.Contains(rawCol.Key)
                || (rawCol.Aliases is not null && rawCol.Aliases.Any(flsRestricted.Contains))
                || DataExchangeSecurityPolicy.IsHardDeniedField(rawCol.Key);

            if (!isSensitiveCol)
                continue;

            restrictedFieldKeys.Add(rawCol.Key);
            sensitiveMappedHeaders.Add(rawCol.Key);
            if (!string.IsNullOrWhiteSpace(rawCol.DisplayNameEn))
                sensitiveMappedHeaders.Add(rawCol.DisplayNameEn.Trim());
            if (!string.IsNullOrWhiteSpace(rawCol.DisplayNameAr))
                sensitiveMappedHeaders.Add(rawCol.DisplayNameAr.Trim());
            if (rawCol.Aliases is not null)
            {
                foreach (var alias in rawCol.Aliases)
                {
                    if (!string.IsNullOrWhiteSpace(alias))
                        sensitiveMappedHeaders.Add(alias.Trim());
                }
            }
        }

        var naturalKeyCols = desc.Columns.Where(c => c.IsNaturalKey).ToList();
        var naturalKeyCol = naturalKeyCols.FirstOrDefault();
        var sheetTrackingKey = $"{desc.EntityKey}\u001F{spec.SheetName}";
        if (!state.SeenExternalKeysBySheet.TryGetValue(sheetTrackingKey, out var seenExternalKeys))
        {
            seenExternalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            state.SeenExternalKeysBySheet[sheetTrackingKey] = seenExternalKeys;
        }
        if (!state.SeenNaturalKeysBySheet.TryGetValue(sheetTrackingKey, out var seenNaturalKeys))
        {
            seenNaturalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            state.SeenNaturalKeysBySheet[sheetTrackingKey] = seenNaturalKeys;
        }
        var parentLookupCols = desc
            .Columns.Where(c =>
                c.DataType == DataExchangeColumnType.Lookup
                && !string.IsNullOrWhiteSpace(c.LookupEntityKey)
                && mappedFieldKeys.Contains(c.Key)
                && SplitLookupEntityKeys(c.LookupEntityKey)
                    .Any(k => desc.ParentEntityKeys.Contains(k, StringComparer.OrdinalIgnoreCase))
            )
            .ToList();
        var selfFkCols = desc
            .Columns.Where(c =>
                c.DataType == DataExchangeColumnType.Lookup
                && SplitLookupEntityKeys(c.LookupEntityKey)
                    .Any(k => string.Equals(k, desc.EntityKey, StringComparison.OrdinalIgnoreCase))
                && mappedFieldKeys.Contains(c.Key)
            )
            .ToList();

        ms.Position = 0;
        var rawRows = new List<SpreadsheetRow>();
        await foreach (
            var row in _streamEngine.ReadRowsAsync(
                ms,
                $"job.{job.FileFormat}",
                job.IsMultiSheet ? spec.SheetName : null,
                hostCt
            )
        )
        {
            rawRows.Add(row);
        }

        state.TotalRowsProcessed += rawRows.Count;
        var headers =
            rawRows.Count > 0
                ? rawRows[0]
                    .Cells.Keys.Where(h => !SpreadsheetValueNormalizer.IsDiagnosticHeader(h))
                    .ToList()
                : spec.Mappings.Select(m => m.SourceColumnHeader).Distinct().ToList();

        var inSheetSelfKeys = CollectInSheetSelfKeys(
            rawRows,
            spec,
            colsByKey,
            desc,
            naturalKeyCol,
            selfFkCols,
            job.TimeZoneId
        );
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

        var sheetCtx = new ImportSheetExecutionContext(
            TenantId: tenantId,
            Job: job,
            Spec: spec,
            Provider: provider,
            Descriptor: desc,
            ColumnsByKey: colsByKey,
            PermissionResource: permissionResource,
            MappedFieldKeys: mappedFieldKeys,
            MappedCustomFieldKeys: mappedCfKeys,
            SensitiveMappedHeaders: sensitiveMappedHeaders,
            RestrictedFieldKeys: restrictedFieldKeys,
            NaturalKeyColumn: naturalKeyCol,
            NaturalKeyColumns: naturalKeyCols,
            ParentLookupColumns: parentLookupCols,
            SelfFkColumns: selfFkCols,
            InSheetSelfKeys: inSheetSelfKeys,
            SeenExternalKeys: seenExternalKeys,
            SeenNaturalKeys: seenNaturalKeys,
            OnboardingMode: onboardingMode,
            ExecutionContext: execContext,
            SheetRejectedRows: [],
            Pass2SelfFkPayloads: []
        );

        try
        {
            foreach (var chunkRaw in rawRows.Chunk(ChunkSize))
            {
                if (await IsCancellationRequestedAsync(job.Id, runCt, hostCt))
                {
                    state.Cancelled = true;
                    break;
                }

                if (!await ProcessImportChunkAsync(chunkRaw, sheetCtx, state, hostCt))
                {
                    state.Cancelled = true;
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (!hostCt.IsCancellationRequested)
        {
            state.Cancelled = true;
        }

        // Pass 2 Self-FK update pass writes self-parent references after all committed Pass 1 rows exist
        if (!state.Cancelled && sheetCtx.Pass2SelfFkPayloads.Count > 0)
        {
            if (!HasPerm(desc.RequiredUpdatePermission))
            {
                foreach (var (payload, rawCells) in sheetCtx.Pass2SelfFkPayloads)
                {
                    sheetCtx.SheetRejectedRows.Add(
                        new RejectedWorkbookRow(
                            payload.RowNumber,
                            "PERMISSION_DENIED",
                            selfFkCols[0].Key,
                            $"Missing required permission '{desc.RequiredUpdatePermission}' to resolve self-referencing fields in Pass 2.",
                            null,
                            RedactSensitiveRawCells(rawCells, sheetCtx)
                        )
                    );
                }
            }
            else
            {
                var pass2Fields = selfFkCols
                    .Select(c => c.Key)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var nkCol in naturalKeyCols)
                    pass2Fields.Add(nkCol.Key);
                pass2Fields.Add("ExternalKey");

                var pass2Context = execContext with
                {
                    Mode = DataExchangeImportMode.Update,
                    MappedFields = pass2Fields,
                    CancellationToken = runCt,
                };

                try
                {
                    foreach (var p2Chunk in sheetCtx.Pass2SelfFkPayloads.Chunk(ChunkSize))
                    {
                        if (await IsCancellationRequestedAsync(job.Id, runCt, hostCt))
                        {
                            state.Cancelled = true;
                            break;
                        }

                        var payloads = p2Chunk.Select(x => x.Payload).ToList();
                        var rawCellsByRow = p2Chunk.ToDictionary(
                            x => x.Payload.RowNumber,
                            x => x.RawCells
                        );
                        await ResolveChunkLookupsAsync(
                            tenantId,
                            desc,
                            payloads,
                            state.SessionResolvedKeys,
                            runCt,
                            DataExchangeImportMode.Update
                        );

                        DataExchangeChunkResult pass2Result;
                        using (BeginTenantScopedRls("DataExchangeOrchestrator.ExecutePass2Chunk"))
                        {
                            pass2Result = await provider.ExecuteChunkAsync(payloads, pass2Context);
                        }

                        var chunkHadRejection = false;
                        foreach (var outcome in pass2Result.Outcomes)
                        {
                            if (outcome.Success)
                                continue;

                            chunkHadRejection = true;
                            var rawCells = rawCellsByRow.TryGetValue(
                                outcome.RowNumber,
                                out var foundRaw
                            )
                                ? foundRaw
                                : new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

                            sheetCtx.SheetRejectedRows.Add(
                                new RejectedWorkbookRow(
                                    outcome.RowNumber,
                                    outcome.ErrorCode ?? "SELF_FK_PASS2_FAILED",
                                    outcome.ErrorColumn ?? selfFkCols[0].Key,
                                    outcome.ErrorMessage
                                        ?? "Failed to resolve self-referencing foreign key in Pass 2.",
                                    null,
                                    RedactSensitiveRawCells(rawCells, sheetCtx)
                                )
                            );
                        }

                        if (
                            chunkHadRejection
                            && !await TrySaveChunkProgressAsync(
                                sheetCtx.Job,
                                state.TotalRowsProcessed,
                                state.TotalProcessedRows,
                                state.TotalCommitted,
                                state.TotalCreated,
                                state.TotalUpdated,
                                state.TotalRejected + sheetCtx.SheetRejectedRows.Count,
                                hostCt
                            )
                        )
                        {
                            state.Cancelled = true;
                            break;
                        }
                    }
                }
                catch (OperationCanceledException) when (!hostCt.IsCancellationRequested)
                {
                    state.Cancelled = true;
                }
            }
        }

        if (sheetCtx.SheetRejectedRows.Count > 0)
        {
            state.TotalRejected += sheetCtx.SheetRejectedRows.Count;
            state.RejectedSheets.Add(
                new RejectedWorkbookSheetSpec(
                    spec.SheetName,
                    spec.EntityKey,
                    headers,
                    sheetCtx.SheetRejectedRows
                )
            );
        }
    }

    private static HashSet<string> CollectInSheetSelfKeys(
        List<SpreadsheetRow> rawRows,
        DataExchangeSheetMappingInputDto spec,
        Dictionary<string, DataExchangeColumnDescriptor> colsByKey,
        DataExchangeEntityDescriptor desc,
        DataExchangeColumnDescriptor? naturalKeyCol,
        List<DataExchangeColumnDescriptor> selfFkCols,
        string? defaultTimeZoneId = null
    )
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (selfFkCols.Count == 0)
            return keys;

        foreach (var r in rawRows)
        {
            var tmpErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                r.SheetName,
                r.RowNumber,
                r.Cells,
                spec.Mappings,
                colsByKey,
                spec.Mode,
                out var vals,
                defaultTimeZoneId
            );
            if (tmpErrs.Count > 0)
                continue;
            if (vals.TryGetValue("ExternalKey", out var ek) && !string.IsNullOrWhiteSpace(ek))
                keys.Add(ek.Trim());
            var nk =
                naturalKeyCol is not null && vals.TryGetValue(naturalKeyCol.Key, out var nv)
                    ? nv
                    : null;
            if (!string.IsNullOrWhiteSpace(nk))
                keys.Add(nk.Trim());
            foreach (var sec in ExtractSecondaryLookupKeys(desc, vals, nk))
                keys.Add(sec);
        }

        return keys;
    }
}
