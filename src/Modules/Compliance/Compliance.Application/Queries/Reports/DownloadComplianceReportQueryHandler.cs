using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Application.Services;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Renders a persisted <c>ComplianceReport</c> via <see cref="ComplianceReportDatasetBuilder"/> and
/// <see cref="IDocumentGenerationService"/> into genuine PDF, XLSX, CSV, TSV, or JSON output while
/// enforcing tenant/platform isolation and <see cref="ComplianceReportExportRedactionHelper"/> FLS.
/// </summary>
public sealed class DownloadComplianceReportQueryHandler(
    IComplianceReportRepository reportRepo,
    ICurrentUser? currentUser = null,
    IPermissionChecker? permissionChecker = null,
    IIdEncryptionService? idEncryption = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null,
    IDocumentGenerationService? documentGeneration = null,
    ComplianceReportDatasetBuilder? datasetBuilder = null
) : IRequestHandler<DownloadComplianceReportQuery, Result<ReportFileDownload>>
{
    public async Task<Result<ReportFileDownload>> Handle(
        DownloadComplianceReportQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
            return Result.Failure<ReportFileDownload>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_reports.view")
        )
        {
            return Result.Failure<ReportFileDownload>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_reports.view."
                )
            );
        }

        var report = await reportRepo.GetByIdAsync(request.ReportId, ct);
        if (report is null)
            return Result.Failure<ReportFileDownload>(Error.NotFound("Report not found"));

        var isPlatformCaller = ComplianceTenantScopeHelper.IsPlatformCaller(currentUser);

        if (report.TenantId is null)
        {
            if (!isPlatformCaller)
            {
                return Result.Failure<ReportFileDownload>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Platform-wide compliance reports are restricted to platform administrators."
                    )
                );
            }
        }
        else
        {
            var reportTenantId = report.TenantId.Value;
            if (!isPlatformCaller)
            {
                var callerTenantId = currentUser.EffectiveTenantId
                    ?? currentUser.ClaimTenantId
                    ?? currentUser.TenantId
                    ?? Guid.Empty;
                if (callerTenantId != reportTenantId)
                {
                    return Result.Failure<ReportFileDownload>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "You do not have access to this tenant's compliance report."
                        )
                    );
                }
            }

            if (
                permissionChecker is not null
                && !await permissionChecker.CanAccessTenantAsync(reportTenantId, ct)
            )
            {
                return Result.Failure<ReportFileDownload>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have access to this tenant's compliance report."
                    )
                );
            }
        }

        if (!report.IsReady)
            // Conflict (not Validation): the request itself is well-formed — the resource just
            // isn't in the right state yet. The controller relies on ErrorType.Conflict -> 409
            // so the frontend can distinguish "still generating, retry" from a real failure.
            return Result.Failure<ReportFileDownload>(
                Error.Conflict("Report is not yet ready. Please wait for generation to complete.")
            );

        var now = DateTime.UtcNow;
        var tenantId =
            report.TenantId is { } ownerTenantId && idEncryption is not null
                ? idEncryption.Encrypt(ownerTenantId)
                : (report.TenantId.HasValue ? request.TenantIdEncrypted : string.Empty);

        var restrictedFields =
            await ComplianceReportExportRedactionHelper.ResolveRestrictedFieldsAsync(
                restrictedFieldsResolver,
                currentUser,
                ct
            );
        var projected = ComplianceReportExportRedactionHelper.Project(
            report,
            tenantId,
            now,
            restrictedFields
        );
        var baseName = projected.ReportTypeRedacted
            ? $"compliance-report-{now:yyyyMMdd}"
            : $"compliance-report-{SanitizeSlug(report.ReportType)}-{now:yyyyMMdd}";

        var builder = datasetBuilder ?? new ComplianceReportDatasetBuilder(
            reportRepo,
            idEncryption: idEncryption
        );

        var normalizedFormat = request.Format?.Trim().ToLowerInvariant() ?? "csv";
        if (normalizedFormat == "json")
        {
            var jsonBytes = await builder.BuildJsonBytesAsync(report, projected, ct: ct);
            return Result.Success(
                new ReportFileDownload(jsonBytes, "application/json", $"{baseName}.json")
            );
        }

        if (documentGeneration is null)
        {
            return Result.Failure<ReportFileDownload>(
                Error.Problem(
                    "Compliance.DocumentGenerationUnavailable",
                    "Document generation service is unavailable."
                )
            );
        }

        var (docFormat, ext) = normalizedFormat switch
        {
            "pdf" => (CoreDocumentFormat.Pdf, "pdf"),
            "xlsx" => (CoreDocumentFormat.Xlsx, "xlsx"),
            "tsv" => (CoreDocumentFormat.Tsv, "tsv"),
            _ => (CoreDocumentFormat.Csv, "csv"),
        };

        var actorDisplay = !string.IsNullOrWhiteSpace(currentUser.Username)
            ? currentUser.Username
            : currentUser.GetClaim("email");

        var model = await builder.BuildForReportAsync(
            report,
            projected,
            locale: request.Locale,
            requestedFormat: docFormat,
            generatedByDisplay: actorDisplay,
            ct: ct
        );

        var rendered = await documentGeneration.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: report.TenantId ?? Guid.Empty,
                Locale: string.IsNullOrWhiteSpace(request.Locale) ? "en" : request.Locale,
                Model: model,
                Format: docFormat,
                FileNameOverride: $"{baseName}.{ext}"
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

    private static string SanitizeSlug(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "report";
        }

        var chars = raw
            .Trim()
            .Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-')
            .ToArray();
        return new string(chars);
    }
}
