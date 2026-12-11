using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

/// <summary>
/// Handler for GenerateAnalyticsReportCommand — on-demand PDF report via
/// <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class GenerateAnalyticsReportCommandHandler
    : IRequestHandler<GenerateAnalyticsReportCommand, Result<byte[]>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GenerateAnalyticsReportCommandHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IDocumentGenerationService documentGenerationService,
        ICurrentUser currentUser,
        IPermissionChecker permissionChecker,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _snapshotRepo = snapshotRepo;
        _documentGenerationService = documentGenerationService;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<byte[]>> Handle(
        GenerateAnalyticsReportCommand request,
        CancellationToken ct
    )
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

        var exportData = await AnalyticsExportDataBuilder.BuildAsync(
            _snapshotRepo,
            _currentUser,
            idEncryption: null,
            _restrictedFieldsResolver,
            request.TenantId,
            request.From,
            request.To,
            currencyOverride: request.Currency,
            includeMrrMovement: true,
            includeHealth: false,
            ct: ct
        );

        var locale =
            !string.IsNullOrWhiteSpace(_currentUser.Language)
            && _currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? "ar"
                : "en";

        var model = EntitlementsReportModelBuilder.BuildAnalyticsReportModel(
            exportData,
            locale,
            forTabularExport: false
        );

        var generated = await _documentGenerationService.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: request.TenantId ?? Guid.Empty,
                Locale: locale,
                Model: model,
                Format: CoreDocumentFormat.Pdf,
                PreferTenantBranding: request.TenantId.HasValue
            ),
            ct
        );

        return generated.IsSuccess
            ? Result.Success(generated.Value.Content)
            : Result.Failure<byte[]>(generated.Error);
    }
}
