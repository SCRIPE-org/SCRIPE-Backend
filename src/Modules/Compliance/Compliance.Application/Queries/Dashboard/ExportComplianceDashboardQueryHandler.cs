using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Application.Services;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Handles <see cref="ExportComplianceDashboardQuery"/> by enforcing <c>compliance_dashboard.export</c>,
/// tenant/platform scoping, server-side DSR projection via <see cref="ComplianceDashboardDatasetBuilder"/>,
/// and branded rendering through <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportComplianceDashboardQueryHandler(
    ComplianceDashboardDatasetBuilder datasetBuilder,
    IDocumentGenerationService documentGeneration,
    ICurrentUser? currentUser = null,
    IRlsElevationScope? rlsElevation = null
) : IRequestHandler<ExportComplianceDashboardQuery, Result<ReportFileDownload>>
{
    public async Task<Result<ReportFileDownload>> Handle(
        ExportComplianceDashboardQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
        {
            return Result.Failure<ReportFileDownload>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_dashboard.export")
        )
        {
            return Result.Failure<ReportFileDownload>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_dashboard.export."
                )
            );
        }

        var isPlatformCaller = ComplianceTenantScopeHelper.IsPlatformCaller(currentUser);
        var callerTenantId = currentUser.EffectiveTenantId
            ?? currentUser.ClaimTenantId
            ?? currentUser.TenantId
            ?? Guid.Empty;

        if (
            !isPlatformCaller
            && request.TenantId.HasValue
            && request.TenantId.Value != callerTenantId
        )
        {
            return Result.Failure<ReportFileDownload>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Cross-tenant compliance dashboard export requires platform administrator access."
                )
            );
        }

        var scopedTenantId = isPlatformCaller ? request.TenantId : callerTenantId;
        using var rlsScope = isPlatformCaller
            ? rlsElevation?.Begin(
                RlsElevationReason.ComplianceDsr,
                "ExportComplianceDashboard.PlatformCaller"
            )
            : null;

        var normalizedFormat = request.Format?.Trim().ToLowerInvariant() ?? "csv";
        var (docFormat, ext) = normalizedFormat switch
        {
            "pdf" => (CoreDocumentFormat.Pdf, "pdf"),
            "xlsx" => (CoreDocumentFormat.Xlsx, "xlsx"),
            "json" => (CoreDocumentFormat.Json, "json"),
            "tsv" => (CoreDocumentFormat.Tsv, "tsv"),
            _ => (CoreDocumentFormat.Csv, "csv"),
        };

        var normalizedLocale =
            !string.IsNullOrWhiteSpace(request.Locale)
            && request.Locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? "ar"
                : "en";

        var actorDisplay = !string.IsNullOrWhiteSpace(currentUser.Username)
            ? currentUser.Username
            : currentUser.GetClaim("email");

        var model = await datasetBuilder.BuildModelAsync(
            scopedTenantId: scopedTenantId,
            locale: normalizedLocale,
            requestedFormat: docFormat,
            generatedByDisplay: actorDisplay,
            ct: ct
        );

        var fileName = $"compliance-dashboard-{DateTime.UtcNow:yyyyMMdd}.{ext}";
        var rendered = await documentGeneration.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: scopedTenantId ?? Guid.Empty,
                Locale: normalizedLocale,
                Model: model,
                Format: docFormat,
                FileNameOverride: fileName
            ),
            ct
        );

        if (rendered.IsFailure)
        {
            return Result.Failure<ReportFileDownload>(rendered.Error);
        }

        return Result.Success(
            new ReportFileDownload(
                rendered.Value.Content,
                rendered.Value.ContentType,
                rendered.Value.FileName
            )
        );
    }
}
