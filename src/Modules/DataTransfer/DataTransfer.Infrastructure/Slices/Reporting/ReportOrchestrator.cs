using System.Diagnostics;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Mapping;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Canonical report dataset orchestrator implementing <see cref="IReportOrchestrator"/> and
/// <see cref="IReportJobRunner"/>. Executes registered <see cref="IReportDatasetProvider"/> implementations
/// strictly under normal tenant DB-RLS, renders synchronously below threshold, or spills to
/// queued <see cref="DataTransferJob"/> execution under RLS ledger-only elevation.
/// Intentionally holds ZERO dependency on <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed partial class ReportOrchestrator : IReportOrchestrator, IReportJobRunner
{
    private const string BlobContainer = "data-transfer";
    private const string ReportImportModeMarker = "Report";

    private readonly DataTransferDbContext _db;
    private readonly IReadOnlyDictionary<string, IReportDatasetProvider> _providers;
    private readonly IDocumentBrandContextResolver _brandContextResolver;
    private readonly IDocumentRenderEngine _renderEngine;
    private readonly IArtifactStorageService _artifactStorage;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IAuditService _auditService;
    private readonly DataTransferOptions _options;
    private readonly ILogger<ReportOrchestrator> _logger;
    private readonly IDataTransferJobWakeupSignal? _wakeupSignal;
    private readonly IDataTransferCancellationRegistry? _cancellationRegistry;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly INotificationService? _notificationService;
    private readonly DataTransferMetrics? _metrics;
    private readonly IAdminInfoResolver? _adminInfoResolver;
    private readonly IAdminPermissionCache? _adminPermissionCache;
    private readonly ITenantMembershipContextResolver? _membershipContextResolver;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly IScopeGrantResolver? _scopeGrantResolver;
    private readonly IPersonalAccessTokenAuthenticator? _patAuthenticator;

    /// <summary>
    /// Initializes a new instance of <see cref="ReportOrchestrator"/>.
    /// </summary>
    public ReportOrchestrator(
        DataTransferDbContext db,
        IEnumerable<IReportDatasetProvider> providers,
        IDocumentBrandContextResolver brandContextResolver,
        IDocumentRenderEngine renderEngine,
        IArtifactStorageService artifactStorage,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IAuditService auditService,
        ILogger<ReportOrchestrator> logger,
        IOptions<DataTransferOptions>? options = null,
        IDataTransferJobWakeupSignal? wakeupSignal = null,
        IDataTransferCancellationRegistry? cancellationRegistry = null,
        IRlsElevationScope? rlsElevation = null,
        INotificationService? notificationService = null,
        DataTransferMetrics? metrics = null,
        IAdminInfoResolver? adminInfoResolver = null,
        IAdminPermissionCache? adminPermissionCache = null,
        ITenantMembershipContextResolver? membershipContextResolver = null,
        ITenantInfoResolver? tenantInfoResolver = null,
        IAccountRevocationCache? accountRevocationCache = null,
        IScopeGrantResolver? scopeGrantResolver = null,
        IPersonalAccessTokenAuthenticator? patAuthenticator = null
    )
    {
        _db = db;
        _providers = providers.ToDictionary(
            p => p.Descriptor.ReportKey,
            StringComparer.OrdinalIgnoreCase
        );
        _brandContextResolver = brandContextResolver;
        _renderEngine = renderEngine;
        _artifactStorage = artifactStorage;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _auditService = auditService;
        _logger = logger;
        _options = options?.Value ?? new DataTransferOptions();
        _wakeupSignal = wakeupSignal;
        _cancellationRegistry = cancellationRegistry;
        _rlsElevation = rlsElevation;
        _notificationService = notificationService;
        _metrics = metrics;
        _adminInfoResolver = adminInfoResolver;
        _adminPermissionCache = adminPermissionCache;
        _membershipContextResolver = membershipContextResolver;
        _tenantInfoResolver = tenantInfoResolver;
        _accountRevocationCache = accountRevocationCache;
        _scopeGrantResolver = scopeGrantResolver;
        _patAuthenticator = patAuthenticator;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ReportCatalogItemDto>>> GetCatalogAsync(
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<ReportCatalogItemDto>>(
                Error.Validation(
                    "DataTransfer.TenantRequired",
                    "Select a tenant context before viewing the report catalog."
                )
            );
        }

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
        {
            return Result.Failure<IReadOnlyList<ReportCatalogItemDto>>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange & Reporting is not enabled for this edition."
                )
            );
        }

        if (!HasPerm("datatransfer.jobs.view"))
        {
            return Result.Failure<IReadOnlyList<ReportCatalogItemDto>>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.jobs.view."
                )
            );
        }

        var exportEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct);
        var items = new List<ReportCatalogItemDto>();

        foreach (var provider in _providers.Values)
        {
            var desc = provider.Descriptor;
            if (!HasPerm(desc.RequiredPermission))
                continue;

            var featureEnabled =
                exportEnabled
                && (
                    string.IsNullOrWhiteSpace(desc.RequiredFeature)
                    || await IsFeatureEnabledAsync(tenantId, desc.RequiredFeature, ct)
                );

            items.Add(
                new ReportCatalogItemDto(
                    ReportKey: desc.ReportKey,
                    OwningModule: desc.OwningModule,
                    TitleEn: desc.TitleEn,
                    TitleAr: desc.TitleAr,
                    DescriptionEn: desc.DescriptionEn,
                    DescriptionAr: desc.DescriptionAr,
                    ArtifactClass: desc.ArtifactClass,
                    SupportedFormats: desc.SupportedFormats,
                    DefaultOrientation: desc.DefaultOrientation,
                    EstimatedMaxSyncRows: desc.EstimatedMaxSyncRows,
                    IsFeatureEnabled: featureEnabled,
                    CanGenerate: featureEnabled && HasPerm(desc.RequiredPermission)
                )
            );
        }

        var sorted = items
            .OrderBy(i => i.OwningModule, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.TitleEn, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success<IReadOnlyList<ReportCatalogItemDto>>(sorted);
    }

    /// <inheritdoc />
    public async Task<Result<GenerateReportResultDto>> GenerateReportAsync(
        GenerateReportRequestDto request,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!DataTransferExecutionGuard.TryEnterReportExecution(out var reentrancyScope))
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Conflict(
                    "DataTransfer.ReentrancyBlocked",
                    "Recursive report generation is not permitted."
                )
            );
        }

        using var _ = reentrancyScope;

        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Validation(
                    "DataTransfer.TenantRequired",
                    "Select a tenant context before generating a report."
                )
            );
        }

        var providerResult = ResolveProviderResult(request.ReportKey);
        if (providerResult.IsFailure)
            return Result.Failure<GenerateReportResultDto>(providerResult.Error);

        var provider = providerResult.Value;
        var desc = provider.Descriptor;

        if (
            !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct)
            || !await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct)
        )
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange & Reporting is not enabled for this edition."
                )
            );
        }

        if (
            !string.IsNullOrWhiteSpace(desc.RequiredFeature)
            && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeature, ct)
        )
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Forbidden(
                    "FeatureDisabled",
                    $"Feature '{desc.RequiredFeature}' is not enabled for this tenant."
                )
            );
        }

        if (!HasPerm("datatransfer.jobs.manage") && !HasPerm("datatransfer.jobs.view"))
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Report generation requires datatransfer.jobs.manage or datatransfer.jobs.view permission."
                )
            );
        }

        if (!HasPerm(desc.RequiredPermission))
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    $"Missing required report permission '{desc.RequiredPermission}'."
                )
            );
        }

        if (
            desc.SupportedFormats is { Count: > 0 }
            && !desc.SupportedFormats.Contains(request.Format)
        )
        {
            return Result.Failure<GenerateReportResultDto>(
                Error.Validation(
                    "DataTransfer.UnsupportedFormat",
                    $"Report '{desc.ReportKey}' does not support format '{request.Format}'."
                )
            );
        }

        var normalizedLocale = NormalizeLocale(request.Locale);
        var orientation = request.Orientation ?? desc.DefaultOrientation;
        var effectiveFromUtc = request.FromUtc ?? request.DateFrom;
        var effectiveToUtc = request.ToUtc ?? request.DateTo;
        var canonicalRequest = request with
        {
            ReportKey = desc.ReportKey,
            Locale = normalizedLocale,
            Orientation = orientation,
            FromUtc = effectiveFromUtc,
            ToUtc = effectiveToUtc,
        };

        if (canonicalRequest.RunInBackground)
        {
            var queued = await EnqueueReportJobAsync(tenantId, desc, canonicalRequest, ct);
            return Result.Success(
                new GenerateReportResultDto(ExecutedSynchronously: false, QueuedJob: queued)
            );
        }

        var sw = Stopwatch.StartNew();
        var (scopeEn, scopeAr) = DataTransferSecurityHelper.DescribeCallerScope(
            _currentUser,
            desc.RequiredPermission,
            tenantId
        );

        var execContext = new ReportExecutionContext(
            TenantId: tenantId,
            ActorUserId: _currentUser.Id ?? Guid.Empty,
            Locale: normalizedLocale,
            TimeZoneId: canonicalRequest.TimeZoneId,
            FromUtc: canonicalRequest.FromUtc,
            ToUtc: canonicalRequest.ToUtc,
            Search: canonicalRequest.Search,
            Filters: canonicalRequest.Filters,
            RequestedFormat: canonicalRequest.Format,
            Orientation: orientation,
            MaxRows: Math.Max(1, _options.MaxReportRows),
            ScopeSummaryEn: scopeEn,
            ScopeSummaryAr: scopeAr
        );

        Result<ReportDocumentModel> datasetResult;
        // CRITICAL: Providers query business data under normal tenant DB-RLS (NO DataExchange RLS elevation).
        using (BeginTenantScopedRls("ReportOrchestrator.BuildDataset"))
        {
            datasetResult = await provider.BuildDatasetAsync(execContext, ct);
        }

        if (datasetResult.IsFailure)
            return Result.Failure<GenerateReportResultDto>(datasetResult.Error);

        var model = datasetResult.Value;
        var totalRows = model.Sections?.Sum(s => s.Rows.Count) ?? 0;
        var syncThreshold = ResolveEffectiveSyncThreshold(desc);

        if (totalRows > syncThreshold)
        {
            var queued = await EnqueueReportJobAsync(tenantId, desc, canonicalRequest, ct);
            return Result.Success(
                new GenerateReportResultDto(ExecutedSynchronously: false, QueuedJob: queued)
            );
        }

        var brand = await _brandContextResolver.ResolveAsync(
            tenantId,
            normalizedLocale,
            canonicalRequest.PreferTenantBranding,
            ct
        );

        var rendered = await _renderEngine.RenderReportAsync(
            model,
            brand,
            canonicalRequest.Format,
            ct
        );
        sw.Stop();

        var ext = FormatToExtension(canonicalRequest.Format);
        await _auditService.LogSecurityEventAsync(
            "REPORT_GENERATED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    ReportKey = desc.ReportKey,
                    Format = ext,
                    Rows = totalRows,
                    Synchronous = true,
                }
            ),
            ct
        );

        _metrics?.RecordExecution(
            kind: "report",
            format: ext,
            status: "sync",
            durationMs: sw.Elapsed.TotalMilliseconds,
            rowsProcessed: totalRows,
            artifactBytes: rendered.Content.LongLength
        );

        return Result.Success(
            new GenerateReportResultDto(ExecutedSynchronously: true, File: rendered)
        );
    }

    private async Task<DataTransferJobDto> EnqueueReportJobAsync(
        Guid tenantId,
        ReportDescriptor desc,
        GenerateReportRequestDto canonicalRequest,
        CancellationToken ct
    )
    {
        var ext = FormatToExtension(canonicalRequest.Format);
        var actorSnapshot = DataExchangeAmbientContext.Capture(_currentUser);
        var ttlHours = _options.ReportRetentionHours > 0 ? _options.ReportRetentionHours : 24.0;

        var job = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = desc.ReportKey,
            ImportMode = ReportImportModeMarker,
            FileFormat = ext,
            OriginalFileName = $"{desc.ReportKey.Replace('.', '-')}-report.{ext}",
            Status = DataTransferJobStatus.Queued,
            TotalRows = 0,
            ProcessedRows = 0,
            CommittedRows = 0,
            TimeZoneId = canonicalRequest.TimeZoneId,
            ActorSnapshotJson = actorSnapshot is null
                ? null
                : JsonSerializer.Serialize(actorSnapshot, DataTransferSecurityHelper.JsonOpts),
            MappingJson = JsonSerializer.Serialize(
                canonicalRequest,
                DataTransferSecurityHelper.JsonOpts
            ),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(ttlHours),
        };

        using (BeginReportLedgerScope("ReportOrchestrator.EnqueueReportJob"))
        {
            _db.Jobs.Add(job);
            await _db.SaveChangesAsync(ct);
        }

        _wakeupSignal?.Signal(job.Id, tenantId);
        return job.ToJobDto();
    }

    private int ResolveEffectiveSyncThreshold(ReportDescriptor desc)
    {
        var configured = Math.Max(1, _options.SyncReportMaxRows);
        return desc.EstimatedMaxSyncRows is > 0
            ? Math.Min(configured, desc.EstimatedMaxSyncRows.Value)
            : configured;
    }

    private Result<IReportDatasetProvider> ResolveProviderResult(string reportKey)
    {
        if (
            !string.IsNullOrWhiteSpace(reportKey)
            && _providers.TryGetValue(reportKey.Trim(), out var provider)
        )
        {
            return Result.Success(provider);
        }

        return Result.Failure<IReportDatasetProvider>(
            Error.NotFound("DataTransfer.UnknownReport", $"Unknown report provider '{reportKey}'.")
        );
    }

    private IDisposable BeginTenantScopedRls(string operation) =>
        _rlsElevation?.Suppress(operation) ?? RlsElevationScope.SuppressAmbient(operation);

    private IDisposable BeginReportLedgerScope(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.DataExchange, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.DataExchange, operation);

    private Guid ResolveTenantIdOrEmpty() => _currentUser.EffectiveTenantId ?? Guid.Empty;

    private bool HasPerm(string permission) =>
        DataTransferSecurityHelper.HasPermission(_currentUser, permission);

    private async Task<bool> IsFeatureEnabledAsync(
        Guid tenantId,
        string featureKey,
        CancellationToken ct
    ) =>
        (tenantId == Guid.Empty && _currentUser.IsSystemProtectedAdmin)
        || await _featureChecker.IsEnabledAsync(tenantId, featureKey, ct);

    private static string NormalizeLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
            ? "ar"
            : "en";

    private static string FormatToExtension(Core.Application.Documents.DocumentFormat format) =>
        format switch
        {
            Core.Application.Documents.DocumentFormat.Pdf => "pdf",
            Core.Application.Documents.DocumentFormat.Xlsx => "xlsx",
            Core.Application.Documents.DocumentFormat.Csv => "csv",
            Core.Application.Documents.DocumentFormat.Tsv => "tsv",
            Core.Application.Documents.DocumentFormat.Json => "json",
            _ => "pdf",
        };

    private static string FormatToContentType(string? extension) =>
        extension?.Trim().ToLowerInvariant() switch
        {
            "pdf" => "application/pdf",
            "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "csv" => "text/csv; charset=utf-8",
            "tsv" => "text/tab-separated-values; charset=utf-8",
            "json" => "application/json; charset=utf-8",
            _ => "application/octet-stream",
        };
}
