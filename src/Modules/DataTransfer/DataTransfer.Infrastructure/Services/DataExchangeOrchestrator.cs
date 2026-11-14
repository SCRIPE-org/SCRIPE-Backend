using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Sovereign engine for SCRIPE Data Exchange Studio handling dual feature gates, compound PBAC,
/// FLS metadata &amp; export enforcement, hard pre-flight quota blocks, partial commits,
/// topological multi-sheet migration DAGs, and 24-hour artifact lifecycle.
/// </summary>
public sealed partial class DataExchangeOrchestrator : IDataExchangeOrchestrator
{
    private const string BlobContainer = "data-transfer";
    private const int ChunkSize = 250;
    private const int SyncRowThreshold = 250;
    private const int OneTimePasswordSyncLimit = 100;
    private const int ThrottledInviteBatchRate = 50;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly DataTransferDbContext _db;
    private readonly IReadOnlyDictionary<string, IEntityDataExchangeProvider> _providers;
    private readonly ISpreadsheetStreamEngine _streamEngine;
    private readonly IBlobStorage _blobStorage;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IQuotaCounterService _quotaCounter;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICustomFieldBatchDataExchangeBridge _customFieldBridge;
    private readonly IEntityTypeRegistry _entityTypeRegistry;
    private readonly IEntityLookupRegistry _entityLookupRegistry;
    private readonly IAuditService _auditService;
    private readonly INotificationService? _notificationService;
    private readonly IDataTransferJobWakeupSignal? _wakeupSignal;
    private readonly IDataTransferCancellationRegistry? _cancellationRegistry;
    private readonly ILogger<DataExchangeOrchestrator> _logger;

    public DataExchangeOrchestrator(
        DataTransferDbContext db,
        IEnumerable<IEntityDataExchangeProvider> providers,
        ISpreadsheetStreamEngine streamEngine,
        IBlobStorage blobStorage,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IQuotaCounterService quotaCounter,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICustomFieldBatchDataExchangeBridge customFieldBridge,
        IEntityTypeRegistry entityTypeRegistry,
        IEntityLookupRegistry entityLookupRegistry,
        IAuditService auditService,
        ILogger<DataExchangeOrchestrator> logger,
        INotificationService? notificationService = null,
        IDataTransferJobWakeupSignal? wakeupSignal = null,
        IDataTransferCancellationRegistry? cancellationRegistry = null
    )
    {
        _db = db;
        _providers = providers.ToDictionary(p => p.EntityKey, StringComparer.OrdinalIgnoreCase);
        _streamEngine = streamEngine;
        _blobStorage = blobStorage;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _quotaCounter = quotaCounter;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _customFieldBridge = customFieldBridge;
        _entityTypeRegistry = entityTypeRegistry;
        _entityLookupRegistry = entityLookupRegistry;
        _auditService = auditService;
        _logger = logger;
        _notificationService = notificationService;
        _wakeupSignal = wakeupSignal;
        _cancellationRegistry = cancellationRegistry;
    }

    private bool TryResolveProvider(string entityKey, out IEntityDataExchangeProvider provider)
    {
        if (string.IsNullOrWhiteSpace(entityKey))
        {
            provider = null!;
            return false;
        }

        var trimmed = entityKey.Trim();
        if (_providers.TryGetValue(trimmed, out provider!))
            return true;

        var hyphenAlias = trimmed.Replace('_', '-');
        if (_providers.TryGetValue(hyphenAlias, out provider!))
            return true;

        var underscoreAlias = trimmed.Replace('-', '_');
        if (_providers.TryGetValue(underscoreAlias, out provider!))
            return true;

        var canonical = NormalizeEntityKeyAlias(trimmed);
        foreach (var candidate in _providers.Values)
        {
            if (NormalizeEntityKeyAlias(candidate.EntityKey).Equals(canonical, StringComparison.OrdinalIgnoreCase))
            {
                provider = candidate;
                return true;
            }
        }

        provider = null!;
        return false;
    }

    private IEntityDataExchangeProvider ResolveProviderOrThrow(string entityKey) =>
        TryResolveProvider(entityKey, out var provider)
            ? provider
            : throw new KeyNotFoundException($"Unknown Data Exchange entity '{entityKey}'.");

    private static string NormalizeEntityKeyAlias(string key) =>
        key.Trim()
            .Replace(".", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

    public async Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context before opening Data Exchange Studio.")
            );
        }

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Forbidden("FeatureDisabled", "Data Exchange Studio is not enabled for this edition.")
            );
        }

        var importStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct);
        var exportStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct);

        var items = new List<DataExchangeEntitySummaryDto>();
        foreach (var provider in _providers.Values)
        {
            var desc = await provider.GetDescriptorAsync(tenantId, ct);
            var moduleImportEnabled =
                string.IsNullOrWhiteSpace(desc.ModuleImportFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, desc.ModuleImportFeatureKey, ct);
            var moduleRequiredEnabled =
                string.IsNullOrWhiteSpace(desc.RequiredFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, desc.RequiredFeatureKey, ct);

            var canView = HasPerm(desc.RequiredViewPermission);
            var canExport = exportStudioEnabled && moduleRequiredEnabled && HasPerm(desc.RequiredExportPermission) && canView;
            var canImport =
                importStudioEnabled
                && moduleRequiredEnabled
                && moduleImportEnabled
                && HasPerm(desc.RequiredImportPermission)
                && (HasPerm(desc.RequiredCreatePermission) || HasPerm(desc.RequiredUpdatePermission));

            if (!canImport && !canExport)
                continue;

            var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, desc, provider, ct);

            items.Add(
                new DataExchangeEntitySummaryDto(
                    EntityKey: desc.EntityKey,
                    OwningModule: desc.OwningModule,
                    DisplayNameEn: desc.DisplayNameEn,
                    DisplayNameAr: desc.DisplayNameAr,
                    DescriptionEn: desc.DescriptionEn,
                    DescriptionAr: desc.DescriptionAr,
                    SupportsBulkAutoCreateLookup: desc.SupportsBulkAutoCreateLookup,
                    SupportsIdentityOnboardingModes: desc.SupportsIdentityOnboardingModes,
                    SupportedModes: desc.SupportedModes,
                    ParentEntityKeys: desc.ParentEntityKeys,
                    RemainingQuotaSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                    QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                    IsImportFeatureEnabled: importStudioEnabled && moduleImportEnabled && moduleRequiredEnabled,
                    IsExportFeatureEnabled: exportStudioEnabled && moduleRequiredEnabled,
                    CanImport: canImport,
                    CanExport: canExport
                )
            );
        }

        var sortedItems = items
            .OrderBy(i => i.OwningModule, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.DisplayNameEn, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success<IReadOnlyList<DataExchangeEntitySummaryDto>>(sortedItems);
    }

    public async Task<Result<DataExchangeDescriptorResponseDto>> GetEntityDescriptorAsync(
        string entityKey,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );
        }

        if (!TryResolveProvider(entityKey, out var provider))
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.NotFound("DataTransfer.UnknownEntity", $"Unknown data exchange entity '{entityKey}'.")
            );
        }

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Forbidden("FeatureDisabled", "Data Exchange Studio is not enabled for this edition.")
            );
        }

        var (effectiveDesc, restricted) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);
        var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, effectiveDesc, provider, ct);

        var importFeature =
            await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct)
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.ModuleImportFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.ModuleImportFeatureKey, ct)
            )
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
            );

        var exportFeature =
            await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
            );

        var canImport =
            importFeature
            && HasPerm(effectiveDesc.RequiredImportPermission)
            && (
                HasPerm(effectiveDesc.RequiredCreatePermission)
                || HasPerm(effectiveDesc.RequiredUpdatePermission)
            );
        var canExport =
            exportFeature
            && HasPerm(effectiveDesc.RequiredExportPermission)
            && HasPerm(effectiveDesc.RequiredViewPermission);

        if (!canImport && !canExport)
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Forbidden("DataTransfer.Forbidden", "You do not hold required import or export permissions for this entity.")
            );
        }

        return Result.Success(
            new DataExchangeDescriptorResponseDto(
                Descriptor: effectiveDesc,
                QuotaUsed: quota.Used,
                QuotaReserved: quota.Reserved,
                QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                QuotaRemainingSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                IsQuotaEnforced: quota.IsEnforced,
                IsImportFeatureEnabled: importFeature,
                IsExportFeatureEnabled: exportFeature,
                CanImport: canImport,
                CanExport: canExport,
                RestrictedFieldKeys: restricted
            )
        );
    }

    public async Task<Result<DataExchangeBinaryFile>> GenerateTemplateAsync(
        string entityKey,
        string format,
        string locale,
        bool multiSheet,
        IReadOnlyList<string>? entityKeys,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeBinaryFile>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
            return Result.Failure<DataExchangeBinaryFile>(Error.Forbidden("FeatureDisabled", "Data Exchange Studio is not enabled for this edition."));

        var fmt = ParseFormat(format);
        if (multiSheet && fmt != SpreadsheetFormat.Xlsx)
            fmt = SpreadsheetFormat.Xlsx;

        var requestedKeys = multiSheet && entityKeys is { Count: > 0 }
            ? entityKeys
            : [entityKey];

        var specs = new List<MultiTabTemplateSheetSpec>();
        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in requestedKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!TryResolveProvider(key, out var provider))
                return Result.Failure<DataExchangeBinaryFile>(Error.NotFound("DataTransfer.UnknownEntity", $"Unknown entity '{key}'."));

            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);
            if (!HasPerm(desc.RequiredImportPermission) && !HasPerm(desc.RequiredViewPermission))
                return Result.Failure<DataExchangeBinaryFile>(Error.Forbidden("DataTransfer.Forbidden", $"Missing permissions for '{key}'."));

            descriptors[key] = desc;
            var tabName = MakeSafeSheetName(desc.DisplayNameEn);
            specs.Add(new MultiTabTemplateSheetSpec(tabName, key, desc));
        }

        var ordered = DataExchangeMappingHelper.TopologicalSortSheets(specs, s => s.EntityKey, descriptors);

        using var ms = new MemoryStream();
        await _streamEngine.WriteMultiTabTemplateAsync(ms, fmt, ordered, locale, ct);

        var ext = FormatToExtension(fmt);
        var contentType = FormatToContentType(fmt);
        var baseName = multiSheet ? "scripe-migration-template" : $"{entityKey.Replace('.', '-')}-template";
        return Result.Success(new DataExchangeBinaryFile(ms.ToArray(), contentType, $"{baseName}.{ext}"));
    }

    public async Task<Result<DataExchangeInspectResponseDto>> InspectUploadAsync(
        string entityKey,
        Stream fileStream,
        string fileName,
        bool multiSheet,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeInspectResponseDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        var gateCheck = await EnsureImportGateAsync(tenantId, entityKey, DataExchangeImportMode.Upsert, multiSheet, requireWriteModes: false, ct);
        if (gateCheck.IsFailure)
            return Result.Failure<DataExchangeInspectResponseDto>(gateCheck.Error);

        using var buffered = new MemoryStream();
        await fileStream.CopyToAsync(buffered, ct);
        buffered.Position = 0;

        SpreadsheetInspectResult inspected;
        try
        {
            inspected = await _streamEngine.ValidateAndInspectAsync(buffered, fileName, ct);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.Validation("DataTransfer.InvalidFile", ex.Message)
            );
        }

        if (inspected.Sheets.Count == 0 || inspected.Sheets.All(s => s.IsEmpty))
        {
            return Result.Failure<DataExchangeInspectResponseDto>(
                Error.Validation("DataTransfer.EmptyFile", "Uploaded spreadsheet contains no data sheets or headers.")
            );
        }

        // Load all effective descriptors available for matching
        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);
        if (TryResolveProvider(entityKey, out var primaryProvider))
        {
            var (d, _) = await BuildEffectiveDescriptorAsync(tenantId, primaryProvider, ct);
            descriptors[entityKey] = d;
        }
        if (multiSheet)
        {
            foreach (var p in _providers.Values)
            {
                if (!descriptors.ContainsKey(p.EntityKey))
                {
                    var (d, _) = await BuildEffectiveDescriptorAsync(tenantId, p, ct);
                    descriptors[p.EntityKey] = d;
                }
            }
        }

        var uploadId = Guid.NewGuid();
        var ext = FormatToExtension(inspected.Format);
        var stagingKey = BuildStagingBlobKey(tenantId, uploadId, ext);
        buffered.Position = 0;
        await _blobStorage.UploadAsync(BlobContainer, stagingKey, buffered, FormatToContentType(inspected.Format), ct);

        var inspectedSheets = new List<DataExchangeInspectedSheetDto>(inspected.Sheets.Count);
        foreach (var sheet in inspected.Sheets)
        {
            var matchedEntityKey = ResolveSheetEntityKey(sheet.SheetName, entityKey, descriptors, multiSheet);
            descriptors.TryGetValue(matchedEntityKey, out var sheetDesc);
            var suggested = sheetDesc is null
                ? []
                : DataExchangeMappingHelper.AutoMapHeaders(sheet.Headers, sheetDesc.Columns);

            inspectedSheets.Add(
                new DataExchangeInspectedSheetDto(
                    SheetName: sheet.SheetName,
                    SuggestedEntityKey: matchedEntityKey,
                    Headers: sheet.Headers,
                    SampleRows: sheet.SampleRows,
                    EstimatedRowCount: sheet.EstimatedRowCount,
                    IsEmpty: sheet.IsEmpty,
                    SuggestedMappings: suggested
                )
            );
        }

        return Result.Success(
            new DataExchangeInspectResponseDto(
                UploadId: uploadId,
                FileName: Path.GetFileName(fileName),
                Format: ext,
                ByteSize: inspected.ByteSize,
                EntityKey: entityKey,
                IsMultiSheet: multiSheet,
                Sheets: inspectedSheets
            )
        );
    }

    public async Task<Result<DataExchangeDryRunResponseDto>> DryRunAsync(
        DataExchangeDryRunRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        var sheetSpecs = NormalizeSheetInputs(
            request.IsMultiSheet,
            request.EntityKey,
            request.Mode,
            request.Mappings,
            request.SheetMappings
        );
        if (sheetSpecs.Count == 0)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.Validation("DataTransfer.MissingMappings", "Map at least one column before validating."));

        foreach (var spec in sheetSpecs)
        {
            var gate = await EnsureImportGateAsync(tenantId, spec.EntityKey, spec.Mode, request.IsMultiSheet, requireWriteModes: true, ct);
            if (gate.IsFailure)
                return Result.Failure<DataExchangeDryRunResponseDto>(gate.Error);
        }

        var ext = FormatToExtension(ParseFormat(request.Format));
        var stagingKey = BuildStagingBlobKey(tenantId, request.UploadId, ext);
        await using var sourceStream = await _blobStorage.DownloadAsync(BlobContainer, stagingKey, ct);
        if (sourceStream is null)
            return Result.Failure<DataExchangeDryRunResponseDto>(Error.NotFound("DataTransfer.StagingExpired", "Uploaded session expired or was not found. Re-upload the file."));

        using var ms = new MemoryStream();
        await sourceStream.CopyToAsync(ms, ct);
        ms.Position = 0;

        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in sheetSpecs)
        {
            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, ResolveProviderOrThrow(spec.EntityKey), ct);
            descriptors[spec.EntityKey] = desc;
        }

        var orderedSpecs = DataExchangeMappingHelper.TopologicalSortSheets(sheetSpecs, s => s.EntityKey, descriptors);

        var totalRows = 0;
        var validRows = 0;
        var invalidRows = 0;
        var estNew = 0;
        var estUpd = 0;
        var allQuotaPassed = true;
        string? firstDenialReason = null;
        var summaries = new List<DataExchangeDryRunSheetSummaryDto>();
        var sampleErrors = new List<DataExchangeRowValidationError>();

        foreach (var spec in orderedSpecs)
        {
            var provider = ResolveProviderOrThrow(spec.EntityKey);
            var desc = descriptors[spec.EntityKey];
            var colsByKey = desc.Columns.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
            var permissionResource = ResolvePermissionResource(desc);
            var mappedCfKeys = spec.Mappings
                .Where(m => m.TargetFieldKey.StartsWith("cf:", StringComparison.OrdinalIgnoreCase))
                .Select(m => m.TargetFieldKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            ms.Position = 0;
            var sTotal = 0;
            var sValid = 0;
            var sInvalid = 0;
            var sheetValidPayloads = new List<DataExchangeRowPayload>();

            await foreach (var row in _streamEngine.ReadRowsAsync(ms, $"staging.{ext}", request.IsMultiSheet ? spec.SheetName : null, ct))
            {
                sTotal++;
                var rowErrs = DataExchangeMappingHelper.ValidateAndNormalizeRow(
                    row.SheetName,
                    row.RowNumber,
                    row.Cells,
                    spec.Mappings,
                    colsByKey,
                    spec.Mode,
                    out var normalizedValues
                );

                if (rowErrs.Count > 0)
                {
                    sInvalid++;
                    if (sampleErrors.Count < 50)
                        sampleErrors.AddRange(rowErrs.Take(50 - sampleErrors.Count));
                    continue;
                }

                normalizedValues.TryGetValue("ExternalKey", out var extKey);
                var payload = new DataExchangeRowPayload(
                    row.SheetName,
                    row.RowNumber,
                    extKey,
                    normalizedValues,
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                );

                var domainErrs = await provider.ValidateRowAsync(
                    payload,
                    new DataExchangeExecutionContext(
                        tenantId,
                        _currentUser.Id ?? Guid.Empty,
                        request.UploadId,
                        spec.Mode,
                        spec.Mappings.Select(m => m.TargetFieldKey).ToHashSet(StringComparer.OrdinalIgnoreCase),
                        request.OnboardingMode,
                        request.AllowCreateMissingLookups,
                        request.TimeZoneId,
                        ct
                    )
                );

                if (domainErrs.Count > 0)
                {
                    sInvalid++;
                    if (sampleErrors.Count < 50)
                        sampleErrors.AddRange(domainErrs.Take(50 - sampleErrors.Count));
                    continue;
                }

                sValid++;
                sheetValidPayloads.Add(payload);
            }

            if (mappedCfKeys.Count > 0 && sheetValidPayloads.Count > 0)
            {
                var cfItems = sheetValidPayloads
                    .Select(p => new CustomFieldBatchValidationItem(p.RowNumber, p.Values))
                    .ToList();
                var cfErrors = await _customFieldBridge.ValidateBatchAsync(
                    desc.EntityKey,
                    permissionResource,
                    mappedCfKeys,
                    cfItems,
                    ct
                );
                if (cfErrors.Count > 0)
                {
                    var badRows = cfErrors.Select(e => e.RowNumber).ToHashSet();
                    sValid = Math.Max(0, sValid - badRows.Count);
                    sInvalid += badRows.Count;
                    if (sampleErrors.Count < 50)
                        sampleErrors.AddRange(cfErrors.Take(50 - sampleErrors.Count));
                }
            }

            var (sheetNew, sheetUpd) = await EstimateNetNewInsertsAsync(
                tenantId,
                desc,
                spec.Mode,
                sheetValidPayloads,
                ct
            );

            var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, desc, provider, ct);
            var sheetQuotaPassed = true;
            string? sheetDenial = null;
            if (quota.IsEnforced && quota.MaxLimit != -1 && sheetNew > quota.RemainingSlots)
            {
                sheetQuotaPassed = false;
                allQuotaPassed = false;
                sheetDenial =
                    $"Hard quota block for '{desc.DisplayNameEn}': {sheetNew} net new record(s) required, only {quota.RemainingSlots} of {quota.MaxLimit} slot(s) remaining.";
                firstDenialReason ??= sheetDenial;
            }

            totalRows += sTotal;
            validRows += sValid;
            invalidRows += sInvalid;
            estNew += sheetNew;
            estUpd += sheetUpd;

            summaries.Add(
                new DataExchangeDryRunSheetSummaryDto(
                    SheetName: spec.SheetName,
                    EntityKey: spec.EntityKey,
                    TotalRows: sTotal,
                    ValidRows: sValid,
                    InvalidRows: sInvalid,
                    EstimatedNewInserts: sheetNew,
                    EstimatedUpdates: sheetUpd,
                    QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                    QuotaRemainingSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                    QuotaPassed: sheetQuotaPassed,
                    QuotaDenialReason: sheetDenial
                )
            );
        }

        if (
            request.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && totalRows > OneTimePasswordSyncLimit
        )
        {
            allQuotaPassed = false;
            firstDenialReason ??=
                $"One-time auto-generated passwords are restricted to synchronous imports of <= {OneTimePasswordSyncLimit} rows (file has {totalRows}). Use StagedPendingInvite or ThrottledActivationEmails for larger batches.";
        }

        var syncEligible =
            totalRows <= SyncRowThreshold
            && (request.OnboardingMode != DataExchangeIdentityOnboardingMode.OneTimeAutoPassword || totalRows <= OneTimePasswordSyncLimit);

        return Result.Success(
            new DataExchangeDryRunResponseDto(
                UploadId: request.UploadId,
                CanExecute: validRows > 0 && allQuotaPassed,
                ExecutedSyncEligible: syncEligible,
                TotalRows: totalRows,
                ValidRows: validRows,
                InvalidRows: invalidRows,
                EstimatedNewInserts: estNew,
                EstimatedUpdates: estUpd,
                QuotaPassed: allQuotaPassed,
                QuotaDenialReason: firstDenialReason,
                SheetSummaries: summaries,
                SampleErrors: sampleErrors
            )
        );
    }

    public async Task<Result<DataExchangeExecuteImportResponseDto>> ExecuteImportAsync(
        DataExchangeExecuteImportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        var sheetSpecs = NormalizeSheetInputs(
            request.IsMultiSheet,
            request.EntityKey,
            request.Mode,
            request.Mappings,
            request.SheetMappings
        );
        if (sheetSpecs.Count == 0)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(Error.Validation("DataTransfer.MissingMappings", "Map at least one column before importing."));

        foreach (var spec in sheetSpecs)
        {
            var gate = await EnsureImportGateAsync(tenantId, spec.EntityKey, spec.Mode, request.IsMultiSheet, requireWriteModes: true, ct);
            if (gate.IsFailure)
                return Result.Failure<DataExchangeExecuteImportResponseDto>(gate.Error);
        }

        // Pre-flight dry run guarantees Hard Quota Block BEFORE any write
        var dryRun = await DryRunAsync(
            new DataExchangeDryRunRequestDto(
                request.UploadId,
                request.Format,
                request.EntityKey,
                request.IsMultiSheet,
                request.Mode,
                request.OnboardingMode,
                request.AllowCreateMissingLookups,
                request.TimeZoneId,
                request.Mappings,
                request.SheetMappings
            ),
            ct
        );
        if (dryRun.IsFailure)
            return Result.Failure<DataExchangeExecuteImportResponseDto>(dryRun.Error);

        if (!dryRun.Value.QuotaPassed)
        {
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.QuotaExceeded",
                    dryRun.Value.QuotaDenialReason ?? "Tenant quota exceeded for requested new records."
                )
            );
        }

        if (
            request.OnboardingMode == DataExchangeIdentityOnboardingMode.OneTimeAutoPassword
            && dryRun.Value.TotalRows > OneTimePasswordSyncLimit
        )
        {
            return Result.Failure<DataExchangeExecuteImportResponseDto>(
                Error.Validation(
                    "DataTransfer.OneTimePasswordLimit",
                    $"One-time password generation supports at most {OneTimePasswordSyncLimit} rows synchronously."
                )
            );
        }

        var ext = FormatToExtension(ParseFormat(request.Format));
        var stagingKey = BuildStagingBlobKey(tenantId, request.UploadId, ext);
        var primaryProvider = ResolveProviderOrThrow(request.EntityKey);
        var (primaryDesc, _) = await BuildEffectiveDescriptorAsync(tenantId, primaryProvider, ct);

        var sheetDescriptors = new Dictionary<string, DataExchangeEntityDescriptor>(StringComparer.OrdinalIgnoreCase)
        {
            [request.EntityKey] = primaryDesc,
        };
        foreach (var spec in sheetSpecs)
        {
            if (!sheetDescriptors.ContainsKey(spec.EntityKey))
            {
                var (specDesc, _) = await BuildEffectiveDescriptorAsync(tenantId, ResolveProviderOrThrow(spec.EntityKey), ct);
                sheetDescriptors[spec.EntityKey] = specDesc;
            }
        }

        var targetQuotaResourceType = !string.IsNullOrWhiteSpace(primaryDesc.QuotaResourceType)
            ? primaryDesc.QuotaResourceType
            : sheetSpecs
                .Select(s => sheetDescriptors[s.EntityKey].QuotaResourceType)
                .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r));

        var quotaEstimatedNewInserts = !string.IsNullOrWhiteSpace(targetQuotaResourceType)
            ? dryRun
                .Value.SheetSummaries.Where(s =>
                    sheetDescriptors.TryGetValue(s.EntityKey, out var sDesc)
                    && string.Equals(sDesc.QuotaResourceType, targetQuotaResourceType, StringComparison.OrdinalIgnoreCase)
                )
                .Sum(s => s.EstimatedNewInserts)
            : 0;

        Guid? quotaLeaseId = null;
        var reservedSlots = 0;
        if (!string.IsNullOrWhiteSpace(targetQuotaResourceType) && quotaEstimatedNewInserts > 0)
        {
            var lease = await _quotaCounter.TryReserveSlotsAsync(
                tenantId,
                targetQuotaResourceType,
                quotaEstimatedNewInserts,
                TimeSpan.FromHours(2),
                $"datatransfer:{request.UploadId:N}",
                ct
            );
            if (!lease.Allowed)
            {
                return Result.Failure<DataExchangeExecuteImportResponseDto>(
                    Error.Validation(
                        "DataTransfer.QuotaExceeded",
                        lease.DenialReason ?? "Hard quota reservation block prevented import."
                    )
                );
            }
            quotaLeaseId = lease.LeaseId;
            reservedSlots = lease.ReservedCount;
        }

        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);
        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = request.IsMultiSheet ? DataTransferJobKind.MultiSheetMigration : DataTransferJobKind.Import,
            EntityKey = request.EntityKey,
            IsMultiSheet = request.IsMultiSheet,
            ImportMode = request.Mode.ToString(),
            OnboardingMode = request.OnboardingMode.ToString(),
            AllowCreateMissingLookups = request.AllowCreateMissingLookups,
            FileFormat = ext,
            OriginalFileName = request.OriginalFileName,
            Status = DataTransferJobStatus.Queued,
            TotalRows = dryRun.Value.TotalRows,
            ValidRows = dryRun.Value.ValidRows,
            QuotaResourceType = targetQuotaResourceType,
            QuotaLeaseId = quotaLeaseId,
            ReservedQuotaSlots = reservedSlots,
            SourceBlobKey = stagingKey,
            ActorSnapshotJson = actorSnapshot is null ? null : JsonSerializer.Serialize(actorSnapshot, JsonOpts),
            MappingJson = request.Mappings is null ? null : JsonSerializer.Serialize(request.Mappings, JsonOpts),
            SheetMappingsJson = JsonSerializer.Serialize(sheetSpecs, JsonOpts),
            TimeZoneId = request.TimeZoneId,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        // Synchronous path when <= 250 rows (or OneTimeAutoPassword <= 100) AND background mode was not explicitly requested
        if (dryRun.Value.ExecutedSyncEligible && !request.RunInBackground)
        {
            var (executedResult, ephemeralCredentials) = await ExecuteJobCoreAsync(job, ct);
            return Result.Success(
                executedResult with { EphemeralCredentials = ephemeralCredentials }
            );
        }

        // Asynchronous queued execution: signal immediate worker for <50ms pickup (1-min cron acts as durable safety net)
        _wakeupSignal?.Signal(job.Id);

        return Result.Success(
            new DataExchangeExecuteImportResponseDto(
                JobId: job.Id,
                Status: DataTransferJobStatus.Queued,
                ExecutedSynchronously: false,
                TotalRows: job.TotalRows,
                CommittedRows: 0,
                CreatedRows: 0,
                UpdatedRows: 0,
                RejectedRows: 0,
                CascadeDeferredRows: 0,
                HasRejectedWorkbook: false,
                RejectedDownloadPath: null,
                ErrorSummary: null,
                EphemeralCredentials: null,
                ProcessedRows: 0
            )
        );
    }

    public async Task<Result<DataExchangeBinaryFile>> ExecuteExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeBinaryFile>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!TryResolveProvider(request.EntityKey, out var provider))
            return Result.Failure<DataExchangeBinaryFile>(Error.NotFound("DataTransfer.UnknownEntity", $"Unknown entity '{request.EntityKey}'."));

        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden("FeatureDisabled", "Data Exchange Export is not enabled for this edition.")
            );
        }

        var (effectiveDesc, restrictedFields) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);

        if (
            !string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
        )
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden("FeatureDisabled", $"Feature '{effectiveDesc.RequiredFeatureKey}' is not enabled for this tenant.")
            );
        }

        if (!HasPerm(effectiveDesc.RequiredExportPermission) || !HasPerm(effectiveDesc.RequiredViewPermission))
        {
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden("DataTransfer.Forbidden", "Export requires both the entity export and view permissions.")
            );
        }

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
            ct
        );

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = effectiveDesc.EntityKey,
            FileFormat = ext,
            OriginalFileName = $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}",
            Status = DataTransferJobStatus.Completed,
            TotalRows = rowCount,
            ProcessedRows = rowCount,
            CommittedRows = rowCount,
            StartedAtUtc = DateTime.UtcNow,
            CompletedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };
        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_EXPORT",
            JsonSerializer.Serialize(new { TenantId = tenantId, EntityKey = effectiveDesc.EntityKey, Format = ext, Rows = rowCount }),
            ct
        );

        return Result.Success(
            new DataExchangeBinaryFile(
                artifactBytes,
                contentType,
                $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}"
            )
        );
    }

    public async Task<Result<DataTransferJobDto>> EnqueueExportAsync(
        DataExchangeExportRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!TryResolveProvider(request.EntityKey, out var provider))
            return Result.Failure<DataTransferJobDto>(Error.NotFound("DataTransfer.UnknownEntity", $"Unknown entity '{request.EntityKey}'."));

        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden("FeatureDisabled", "Data Exchange Export is not enabled for this edition.")
            );
        }

        var (effectiveDesc, _) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);

        if (
            !string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
            && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
        )
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden("FeatureDisabled", $"Feature '{effectiveDesc.RequiredFeatureKey}' is not enabled for this tenant.")
            );
        }

        if (!HasPerm(effectiveDesc.RequiredExportPermission) || !HasPerm(effectiveDesc.RequiredViewPermission))
        {
            return Result.Failure<DataTransferJobDto>(
                Error.Forbidden("DataTransfer.Forbidden", "Export requires both the entity export and view permissions.")
            );
        }

        var fmt = ParseFormat(request.Format);
        var ext = FormatToExtension(fmt);
        var canonicalRequest = request with { EntityKey = effectiveDesc.EntityKey };
        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = effectiveDesc.EntityKey,
            FileFormat = ext,
            OriginalFileName = $"{effectiveDesc.EntityKey.Replace('.', '-')}-export.{ext}",
            Status = DataTransferJobStatus.Queued,
            TotalRows = 0,
            ProcessedRows = 0,
            CommittedRows = 0,
            ActorSnapshotJson = actorSnapshot is null ? null : JsonSerializer.Serialize(actorSnapshot, JsonOpts),
            MappingJson = JsonSerializer.Serialize(canonicalRequest, JsonOpts),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(ct);

        _wakeupSignal?.Signal(job.Id);

        return Result.Success(MapJob(job));
    }

    private async Task<(byte[] Bytes, int RowCount)> GenerateExportArtifactAsync(
        Guid tenantId,
        IEntityDataExchangeProvider provider,
        DataExchangeEntityDescriptor effectiveDesc,
        IReadOnlySet<string> restrictedFields,
        DataExchangeExportRequestDto request,
        SpreadsheetFormat fmt,
        CancellationToken ct
    )
    {
        var exportCols = effectiveDesc.Columns
            .Where(c => c.Direction != DataExchangeFieldDirection.ImportOnly)
            .ToList();

        if (request.SelectedColumns is { Count: > 0 })
        {
            var selectedSet = request.SelectedColumns.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var filtered = exportCols.Where(c => selectedSet.Contains(c.Key)).ToList();
            if (filtered.Count > 0)
                exportCols = filtered;
        }

        var cfColumns = exportCols.Where(c => c.Key.StartsWith("cf:", StringComparison.OrdinalIgnoreCase)).ToList();
        var permissionResource = ResolvePermissionResource(effectiveDesc);

        var rowsStream = StreamMergedExportRowsAsync(
            provider,
            new DataExchangeExportQuery(
                TenantId: tenantId,
                Search: request.Search,
                SelectedColumns: exportCols.Select(c => c.Key).ToList(),
                Filters: request.Filters,
                RestrictedFields: restrictedFields,
                MaxRows: 50_000
            ),
            effectiveDesc.EntityKey,
            permissionResource,
            cfColumns.Count > 0,
            restrictedFields,
            ct
        );

        var includeAr = string.Equals(request.Locale, "ar", StringComparison.OrdinalIgnoreCase);
        var counter = new RowCountHolder();
        using var ms = new MemoryStream();
        await _streamEngine.WriteDataWorkbookAsync(
            ms,
            fmt,
            MakeSafeSheetName(effectiveDesc.DisplayNameEn),
            exportCols,
            CountRowsAsync(rowsStream, counter, ct),
            includeAr,
            ct
        );

        return (ms.ToArray(), counter.Count);
    }

    public async Task<Result<IReadOnlyList<DataExchangeSavedPresetDto>>> ListPresetsAsync(
        string? entityKey,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<IReadOnlyList<DataExchangeSavedPresetDto>>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.presets.view"))
            return Result.Failure<IReadOnlyList<DataExchangeSavedPresetDto>>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.presets.view."));

        var query = _db.MappingPresets.AsNoTracking().Where(p => !p.IsDeleted && p.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(entityKey))
        {
            var canonicalKey = TryResolveProvider(entityKey, out var prov)
                ? prov.EntityKey
                : entityKey.Trim();
            query = query.Where(p => p.EntityKey == canonicalKey);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term)
                || p.EntityKey.ToLower().Contains(term)
                || p.ImportMode.ToLower().Contains(term)
            );
        }

        var rows = await query.OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name).ToListAsync(ct);
        var dtos = rows.Select(MapPreset).ToList();
        return Result.Success<IReadOnlyList<DataExchangeSavedPresetDto>>(dtos);
    }

    public async Task<Result<DataExchangeSavedPresetDto>> SavePresetAsync(
        SaveMappingPresetRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeSavedPresetDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.presets.manage"))
            return Result.Failure<DataExchangeSavedPresetDto>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.presets.manage."));

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<DataExchangeSavedPresetDto>(Error.Validation("DataTransfer.PresetNameRequired", "Preset name is required."));

        SavedMappingPreset? entity = null;
        if (request.Id.HasValue)
        {
            entity = await _db.MappingPresets.FirstOrDefaultAsync(
                p => p.Id == request.Id.Value && !p.IsDeleted && p.TenantId == tenantId,
                ct
            );
            if (entity is null)
                return Result.Failure<DataExchangeSavedPresetDto>(Error.NotFound("DataTransfer.PresetNotFound", "Mapping preset not found."));
        }
        else
        {
            entity = new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityKey = request.EntityKey,
            };
            _db.MappingPresets.Add(entity);
        }

        entity.Name = request.Name.Trim();
        entity.ImportMode = request.ImportMode.ToString();
        entity.MappingJson = JsonSerializer.Serialize(request.Mappings, JsonOpts);
        entity.IsDefault = request.IsDefault;

        if (request.IsDefault)
        {
            var others = await _db.MappingPresets
                .Where(p => !p.IsDeleted && p.TenantId == tenantId && p.EntityKey == request.EntityKey && p.Id != entity.Id && p.IsDefault)
                .ToListAsync(ct);
            foreach (var other in others)
                other.IsDefault = false;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success(MapPreset(entity));
    }

    public async Task<Result> DeletePresetAsync(Guid presetId, CancellationToken ct = default)
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.presets.manage"))
            return Result.Failure(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.presets.manage."));

        var preset = await _db.MappingPresets.FirstOrDefaultAsync(
            p => p.Id == presetId && !p.IsDeleted && p.TenantId == tenantId,
            ct
        );
        if (preset is null)
            return Result.Failure(Error.NotFound("DataTransfer.PresetNotFound", "Mapping preset not found."));

        preset.IsDeleted = true;
        preset.DeletedAt = DateTime.UtcNow;
        preset.DeletedBy = _currentUser.Id;
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }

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
            return Result.Failure<PagedResult<DataTransferJobDto>>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<PagedResult<DataTransferJobDto>>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.jobs.view."));

        var clampedPage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize, 1, Math.Min(100, PagedResult<DataTransferJobDto>.MaxPageSize));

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
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(j =>
                j.EntityKey.ToLower().Contains(term)
                || (j.OriginalFileName != null && j.OriginalFileName.ToLower().Contains(term))
                || (j.ErrorSummary != null && j.ErrorSummary.ToLower().Contains(term))
                || j.ImportMode.ToLower().Contains(term)
                || j.FileFormat.ToLower().Contains(term)
            );
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((clampedPage - 1) * clampedSize)
            .Take(clampedSize)
            .ToListAsync(ct);

        return Result.Success(
            new PagedResult<DataTransferJobDto>(rows.Select(MapJob).ToList(), total, clampedPage, clampedSize)
        );
    }

    public async Task<Result<DataTransferJobDto>> GetJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<DataTransferJobDto>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.jobs.view."));

        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(
            j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId,
            ct
        );
        return job is null
            ? Result.Failure<DataTransferJobDto>(Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found."))
            : Result.Success(MapJob(job));
    }

    public async Task<Result<DataExchangeStreamFile>> DownloadArtifactAsync(
        Guid jobId,
        string artifactKind,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeStreamFile>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.jobs.view"))
            return Result.Failure<DataExchangeStreamFile>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.jobs.view."));

        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(
            j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId,
            ct
        );
        if (job is null)
            return Result.Failure<DataExchangeStreamFile>(Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found."));

        var isRejected = string.Equals(artifactKind, "rejected", StringComparison.OrdinalIgnoreCase);
        var blobKey = isRejected ? job.RejectedBlobKey : job.ExportBlobKey;
        if (string.IsNullOrWhiteSpace(blobKey))
            return Result.Failure<DataExchangeStreamFile>(Error.NotFound("DataTransfer.ArtifactUnavailable", "Requested artifact is unavailable or expired."));

        var stream = await _blobStorage.DownloadAsync(BlobContainer, blobKey, ct);
        if (stream is null)
            return Result.Failure<DataExchangeStreamFile>(Error.NotFound("DataTransfer.ArtifactUnavailable", "Requested artifact could not be loaded from storage."));

        var fileName = isRejected
            ? $"{job.EntityKey.Replace('.', '-')}-rejected-{job.Id:N}.xlsx"
            : $"{job.EntityKey.Replace('.', '-')}-export-{job.Id:N}.{job.FileFormat}";

        return Result.Success(new DataExchangeStreamFile(stream, FormatToContentType(ParseFormat(isRejected ? "xlsx" : job.FileFormat)), fileName));
    }

    public async Task<Result<DataTransferJobDto>> CancelJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataTransferJobDto>(Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first."));

        if (!HasPerm("datatransfer.jobs.manage"))
            return Result.Failure<DataTransferJobDto>(Error.Forbidden("DataTransfer.Forbidden", "Missing permission datatransfer.jobs.manage."));

        var job = await _db.Jobs.FirstOrDefaultAsync(
            j => j.Id == jobId && !j.IsDeleted && j.TenantId == tenantId,
            ct
        );
        if (job is null)
            return Result.Failure<DataTransferJobDto>(Error.NotFound("DataTransfer.JobNotFound", "Data transfer job not found."));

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
                    Error.Validation("DataTransfer.JobNotCancellable", $"Job in status '{job.Status}' cannot be cancelled.")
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

        if (wasQueued && job.QuotaLeaseId.HasValue)
            await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, 0, ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_JOB_CANCELLED",
            JsonSerializer.Serialize(new { TenantId = tenantId, JobId = job.Id, EntityKey = job.EntityKey, WasQueued = wasQueued }),
            ct
        );

        return Result.Success(MapJob(job));
    }

    public async Task<int> ProcessPendingJobsAsync(CancellationToken ct = default)
    {
        // Background worker scopes run outside HttpContext with CurrentTenantId == null until the
        // claimed job's ActorSnapshotJson / TenantId restores DataExchangeAmbientContext.
        var pendingJobs = await _db.Jobs
            .IgnoreQueryFilters()
            .Where(j =>
                !j.IsDeleted
                && j.Status == DataTransferJobStatus.Queued
                && (j.Kind == DataTransferJobKind.Export || j.SourceBlobKey != null)
            )
            .OrderBy(j => j.CreatedAt)
            .Take(5)
            .ToListAsync(ct);

        var count = 0;
        foreach (var job in pendingJobs)
        {
            if (ct.IsCancellationRequested)
                break;

            if (await ExecuteClaimedJobAsync(job, ct))
                count++;
        }

        return count;
    }

    public async Task<bool> ProcessSingleJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await _db.Jobs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                j => !j.IsDeleted && j.Id == jobId && j.Status == DataTransferJobStatus.Queued,
                ct
            );
        if (job is null)
            return false;

        return await ExecuteClaimedJobAsync(job, ct);
    }

    private async Task<bool> ExecuteClaimedJobAsync(DataTransferJob job, CancellationToken ct)
    {
        if (job.Status != DataTransferJobStatus.Queued)
            return false;

        var snapshot = ResolveWorkerActorSnapshot(job);
        IDisposable? ambientScope = snapshot is not null ? DataExchangeAmbientContext.Begin(snapshot) : null;
        try
        {
            if (job.Kind == DataTransferJobKind.Export)
                await ExecuteExportJobCoreAsync(job, ct);
            else
                await ExecuteJobCoreAsync(job, ct);

            return job.Status != DataTransferJobStatus.Cancelled;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogInformation("Queued DataTransfer job {JobId} was cancelled mid-execution.", job.Id);
            await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);

            if (job.QuotaLeaseId.HasValue)
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, job.CreatedRows, CancellationToken.None);
            return false;
        }
        catch (Exception ex)
        {
            try
            {
                await _db.Entry(job).ReloadAsync(CancellationToken.None);
            }
            catch
            {
                // Keep existing tracked entity if store reload fails transiently
            }

            if (job.Status == DataTransferJobStatus.Cancelled)
            {
                _logger.LogInformation("Queued DataTransfer job {JobId} was concurrently cancelled; preserving Cancelled state.", job.Id);
                await SaveCancelledJobSafeAsync(job, "Job cancelled by user.", CancellationToken.None);

                if (job.QuotaLeaseId.HasValue)
                    await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, job.CreatedRows, CancellationToken.None);
                return false;
            }

            _logger.LogError(ex, "Queued DataTransfer job {JobId} failed.", job.Id);
            await SaveFailedJobSafeAsync(job, "Unexpected processing failure. Quota hold has been released.", CancellationToken.None);

            if (job.QuotaLeaseId.HasValue)
            {
                var committedCount = job.Status == DataTransferJobStatus.Cancelled ? job.CreatedRows : 0;
                await _quotaCounter.ReconcileReservationLeaseAsync(job.QuotaLeaseId.Value, committedCount, CancellationToken.None);
            }
            return false;
        }
        finally
        {
            ambientScope?.Dispose();
        }
    }

    private static DataTransferActorSnapshot? ResolveWorkerActorSnapshot(DataTransferJob job)
    {
        DataTransferActorSnapshot? snapshot = null;
        if (!string.IsNullOrWhiteSpace(job.ActorSnapshotJson))
            snapshot = JsonSerializer.Deserialize<DataTransferActorSnapshot>(job.ActorSnapshotJson, JsonOpts);

        if (snapshot is not null)
        {
            if (job.TenantId.HasValue && (snapshot.ContextTenantId ?? snapshot.ClaimTenantId) != job.TenantId)
                snapshot = snapshot with { ContextTenantId = job.TenantId };
            return snapshot;
        }

        if (!job.TenantId.HasValue)
            return null;

        return new DataTransferActorSnapshot(
            UserId: job.CreatedBy ?? Guid.Empty,
            Username: "system-worker",
            IsAdmin: true,
            IsSuperAdmin: false,
            IsSystemProtectedAdmin: false,
            ClaimTenantId: job.TenantId,
            ContextTenantId: job.TenantId,
            TenantHierarchyPath: null,
            IncludeChildTenants: false,
            IpAddress: null,
            UserAgent: "DataTransferWorker",
            Roles: [],
            Permissions: []
        );
    }

    public async Task<int> CleanupExpiredArtifactsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredJobs = await _db.Jobs
            .IgnoreQueryFilters()
            .Where(j =>
                !j.IsDeleted
                && j.ExpiresAtUtc <= now
                && (j.SourceBlobKey != null || j.RejectedBlobKey != null || j.ExportBlobKey != null)
            )
            .Take(100)
            .ToListAsync(ct);

        var cleaned = 0;
        foreach (var job in expiredJobs)
        {
            if (!string.IsNullOrWhiteSpace(job.SourceBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.SourceBlobKey, ct);
            if (!string.IsNullOrWhiteSpace(job.RejectedBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.RejectedBlobKey, ct);
            if (!string.IsNullOrWhiteSpace(job.ExportBlobKey))
                await _blobStorage.DeleteAsync(BlobContainer, job.ExportBlobKey, ct);

            job.SourceBlobKey = null;
            job.RejectedBlobKey = null;
            job.ExportBlobKey = null;
            job.RowVersion = Guid.NewGuid().ToByteArray();
            cleaned++;
        }

        if (cleaned > 0)
            await _db.SaveChangesAsync(ct);

        return cleaned;
    }
}
