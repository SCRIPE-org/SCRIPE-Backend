using System.Diagnostics;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using DataTransfer.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Synchronous transactional document orchestrator implementing <see cref="IDocumentGenerationService"/>
/// for invoices, payment receipts, payslips, statements, and certificates.
/// Intentionally holds ZERO dependencies on <see cref="IReportDatasetProvider"/>,
/// <see cref="Core.Application.DataExchange.IEntityDataExchangeProvider"/>, or background job persistence.
/// </summary>
public sealed class TransactionalDocumentOrchestrator : IDocumentGenerationService
{
    private readonly IDocumentBrandContextResolver _brandContextResolver;
    private readonly IDocumentRenderEngine _renderEngine;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<TransactionalDocumentOrchestrator> _logger;
    private readonly DataTransferMetrics? _metrics;

    /// <summary>
    /// Initializes a new instance of <see cref="TransactionalDocumentOrchestrator"/>.
    /// </summary>
    public TransactionalDocumentOrchestrator(
        IDocumentBrandContextResolver brandContextResolver,
        IDocumentRenderEngine renderEngine,
        IAuditService auditService,
        ICurrentUser currentUser,
        ILogger<TransactionalDocumentOrchestrator> logger,
        DataTransferMetrics? metrics = null
    )
    {
        _brandContextResolver = brandContextResolver;
        _renderEngine = renderEngine;
        _auditService = auditService;
        _currentUser = currentUser;
        _logger = logger;
        _metrics = metrics;
    }

    /// <inheritdoc />
    public async Task<Result<GeneratedDocumentFile>> GenerateTransactionalDocumentAsync(
        TransactionalDocumentRequest request,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!DataTransferExecutionGuard.TryEnterTransactionalDocument(out var reentrancyScope))
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Conflict(
                    "DataTransfer.ReentrancyBlocked",
                    "Recursive transactional document generation is not permitted."
                )
            );
        }

        using var _ = reentrancyScope;

        if (request.Model is null)
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Validation(
                    "DataTransfer.InvalidDocumentModel",
                    "Transactional document model is required."
                )
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.Model.DocumentNumber)
            || string.IsNullOrWhiteSpace(request.Model.Title)
        )
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Validation(
                    "DataTransfer.InvalidDocumentMetadata",
                    "DocumentNumber and Title are required."
                )
            );
        }

        var effectiveTenantId =
            request.TenantId != Guid.Empty
                ? request.TenantId
                : (_currentUser.EffectiveTenantId ?? Guid.Empty);

        if (effectiveTenantId == Guid.Empty)
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Validation(
                    "DataTransfer.TenantRequired",
                    "Select a tenant context before generating transactional documents."
                )
            );
        }

        if (_currentUser.IsAuthenticated && !_currentUser.CanAccessTenant(effectiveTenantId))
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Forbidden(
                    "DataTransfer.TenantForbidden",
                    "Caller is not authorized to generate transactional documents for this tenant."
                )
            );
        }

        var sw = Stopwatch.StartNew();
        var brand = await _brandContextResolver.ResolveAsync(
            effectiveTenantId,
            request.Locale,
            request.PreferTenantBranding,
            ct
        );

        var rendered = await _renderEngine.RenderTransactionalDocumentAsync(
            request.Model,
            brand,
            request.Format,
            ct
        );

        if (!string.IsNullOrWhiteSpace(request.FileNameOverride))
        {
            var sanitizedName = SanitizeFileName(request.FileNameOverride);
            if (!string.IsNullOrEmpty(sanitizedName))
            {
                rendered = rendered with { FileName = sanitizedName };
            }
        }

        sw.Stop();

        await _auditService.LogSecurityEventAsync(
            "TRANSACTIONAL_DOCUMENT_GENERATED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = effectiveTenantId,
                    Kind = request.Model.Kind.ToString(),
                    DocumentNumber = request.Model.DocumentNumber,
                    Format = request.Format.ToString().ToLowerInvariant(),
                    BrandingMode = brand.Mode.ToString(),
                }
            ),
            ct
        );

        _metrics?.RecordExecution(
            kind: "transactional_document",
            format: request.Format.ToString(),
            status: "sync",
            durationMs: sw.Elapsed.TotalMilliseconds,
            rowsProcessed: request.Model.LineItems.Count,
            artifactBytes: rendered.Content.LongLength
        );

        _logger.LogDebug(
            "Generated synchronous transactional document {Kind} ({DocumentNumber}) for tenant {TenantId} in {ElapsedMs}ms.",
            request.Model.Kind,
            request.Model.DocumentNumber,
            effectiveTenantId,
            sw.ElapsedMilliseconds
        );

        return Result.Success(rendered);
    }

    /// <inheritdoc />
    public async Task<Result<GeneratedDocumentFile>> GenerateReportDocumentAsync(
        ReportDocumentRequest request,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!DataTransferExecutionGuard.TryEnterTransactionalDocument(out var reentrancyScope))
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Conflict(
                    "DataTransfer.ReentrancyBlocked",
                    "Recursive report document generation is not permitted."
                )
            );
        }

        using var _ = reentrancyScope;

        if (request.Model is null)
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Validation(
                    "DataTransfer.InvalidDocumentModel",
                    "Report document model is required."
                )
            );
        }

        if (
            string.IsNullOrWhiteSpace(request.Model.ReportKey)
            || string.IsNullOrWhiteSpace(request.Model.Title)
        )
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Validation(
                    "DataTransfer.InvalidDocumentMetadata",
                    "ReportKey and Title are required."
                )
            );
        }

        var effectiveTenantId =
            request.TenantId != Guid.Empty
                ? request.TenantId
                : (_currentUser.EffectiveTenantId ?? Guid.Empty);

        if (
            effectiveTenantId != Guid.Empty
            && _currentUser.IsAuthenticated
            && !_currentUser.CanAccessTenant(effectiveTenantId)
        )
        {
            return Result.Failure<GeneratedDocumentFile>(
                Error.Forbidden(
                    "DataTransfer.TenantForbidden",
                    "Caller is not authorized to generate report documents for this tenant."
                )
            );
        }

        var sw = Stopwatch.StartNew();
        var brand = await _brandContextResolver.ResolveAsync(
            effectiveTenantId,
            request.Locale,
            request.PreferTenantBranding,
            ct
        );

        var rendered = await _renderEngine.RenderReportAsync(
            request.Model,
            brand,
            request.Format,
            ct
        );

        if (!string.IsNullOrWhiteSpace(request.FileNameOverride))
        {
            var sanitizedName = SanitizeFileName(request.FileNameOverride);
            if (!string.IsNullOrEmpty(sanitizedName))
            {
                rendered = rendered with { FileName = sanitizedName };
            }
        }

        sw.Stop();
        var rowCount = request.Model.Sections?.Sum(s => s.Rows.Count) ?? 0;

        await _auditService.LogSecurityEventAsync(
            "REPORT_DOCUMENT_GENERATED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = effectiveTenantId,
                    ReportKey = request.Model.ReportKey,
                    Format = request.Format.ToString().ToLowerInvariant(),
                    Rows = rowCount,
                    BrandingMode = brand.Mode.ToString(),
                }
            ),
            ct
        );

        _metrics?.RecordExecution(
            kind: "report_document",
            format: request.Format.ToString(),
            status: "sync",
            durationMs: sw.Elapsed.TotalMilliseconds,
            rowsProcessed: rowCount,
            artifactBytes: rendered.Content.LongLength
        );

        return Result.Success(rendered);
    }

    private static string SanitizeFileName(string rawName)
    {
        var leaf = Path.GetFileName(rawName.Trim());
        if (string.IsNullOrWhiteSpace(leaf))
            return string.Empty;

        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(
            leaf.Select(ch => invalid.Contains(ch) || char.IsControl(ch) ? '-' : ch).ToArray()
        ).Trim('.');

        return cleaned.Length > 180 ? cleaned[..180] : cleaned;
    }
}
