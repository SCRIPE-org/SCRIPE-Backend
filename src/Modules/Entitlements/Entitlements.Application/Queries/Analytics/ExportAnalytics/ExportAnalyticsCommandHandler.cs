using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Queries.Analytics.ExportAnalytics;

/// <summary>
/// Handler for ExportAnalyticsCommand — generates CSV/Excel/PDF export of analytics data
/// via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportAnalyticsCommandHandler
    : IRequestHandler<ExportAnalyticsCommand, Result<byte[]>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public ExportAnalyticsCommandHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IDocumentGenerationService documentGenerationService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IPermissionChecker permissionChecker,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _snapshotRepo = snapshotRepo;
        _documentGenerationService = documentGenerationService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<byte[]>> Handle(ExportAnalyticsCommand request, CancellationToken ct)
    {
        if (request.TenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(request.TenantId.Value, ct))
            {
                return Result.Failure<byte[]>(Error.NotFound("Tenant not found."));
            }
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<byte[]>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var format = (request.Format ?? "csv").Trim().ToLowerInvariant();
        if (format is not ("csv" or "excel" or "xlsx" or "pdf"))
        {
            return Result.Failure<byte[]>(
                Error.Validation(
                    "Export.InvalidFormat",
                    "Format must be 'csv', 'excel', 'xlsx', or 'pdf'."
                )
            );
        }

        var exportData = await AnalyticsExportDataBuilder.BuildAsync(
            _snapshotRepo,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver,
            request.TenantId,
            request.From,
            request.To,
            currencyOverride: null,
            includeMrrMovement: request.IncludeMrrMovement,
            includeHealth: request.IncludeHealth,
            ct: ct
        );

        var docFormat = format switch
        {
            "excel" or "xlsx" => CoreDocumentFormat.Xlsx,
            "pdf" => CoreDocumentFormat.Pdf,
            _ => CoreDocumentFormat.Csv,
        };

        var locale =
            !string.IsNullOrWhiteSpace(_currentUser.Language)
            && _currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? "ar"
                : "en";

        var model = EntitlementsReportModelBuilder.BuildAnalyticsReportModel(
            exportData,
            locale,
            forTabularExport: docFormat == CoreDocumentFormat.Csv
        );

        var generated = await _documentGenerationService.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: request.TenantId ?? Guid.Empty,
                Locale: locale,
                Model: model,
                Format: docFormat,
                PreferTenantBranding: request.TenantId.HasValue
            ),
            ct
        );

        return generated.IsSuccess
            ? Result.Success(generated.Value.Content)
            : Result.Failure<byte[]>(generated.Error);
    }
}
