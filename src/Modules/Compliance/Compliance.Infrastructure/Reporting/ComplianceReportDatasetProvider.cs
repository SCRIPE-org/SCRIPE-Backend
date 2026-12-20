using Compliance.Application.Services;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Infrastructure.Reporting;

/// <summary>
/// Sovereign Compliance dataset provider for <c>compliance.audit-report</c>, supporting both
/// persisted <see cref="ComplianceReport"/> snapshots (via <c>filters["reportId"]</c>) and
/// on-demand regulatory audit summaries with full <see cref="ComplianceReportExportRedactionHelper"/>
/// field-level security (FLS) enforcement and strict tenant/platform isolation.
/// </summary>
public sealed class ComplianceReportDatasetProvider(
    ComplianceReportDatasetBuilder datasetBuilder,
    IComplianceReportRepository reportRepo,
    IRegulationProfileRepository regulationRepo,
    ICurrentUser currentUser,
    IPermissionChecker? permissionChecker = null,
    IIdEncryptionService? idEncryption = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null
) : IReportDatasetProvider
{
    public const string ReportKeyValue = ComplianceReportDatasetBuilder.ReportKeyValue;

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "Compliance",
            TitleEn: "Compliance Regulatory Audit Report",
            TitleAr: "تقرير التدقيق التنظيمي للامتثال",
            DescriptionEn: "Detailed regulatory compliance audit covering DSR activity, consent ledger status, retention policies, and GDPR Art. 30 data inventory with FLS enforcement.",
            DescriptionAr: "تدقيق تنظيمي شامل يشمل نشاط طلبات أصحاب البيانات وسجلات الموافقة وسياسات الاحتفاظ ومخزون البيانات مع تطبيق أمان الحقول.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "Compliance.Enabled",
            RequiredPermission: "compliance_reports.view",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
                CoreDocumentFormat.Json,
            ],
            DefaultOrientation: DocumentOrientation.Portrait,
            EstimatedMaxSyncRows: 500
        );

    public async Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!currentUser.IsAuthenticated)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_reports.view")
        )
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_reports.view."
                )
            );
        }

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        Guid? callerScopedTenantId =
            context.TenantId != Guid.Empty
                ? context.TenantId
                : (isPlatformCaller ? (Guid?)null : Guid.Empty);

        ComplianceReport report;
        if (TryResolveFilterReportId(context.Filters, out var requestedReportId))
        {
            var found = await reportRepo.GetByIdAsync(requestedReportId, ct);
            if (found is null)
            {
                return Result.Failure<ReportDocumentModel>(Error.NotFound("Report not found"));
            }

            if (found.TenantId is null)
            {
                if (!isPlatformCaller)
                {
                    return Result.Failure<ReportDocumentModel>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "Platform-wide compliance reports are restricted to platform administrators."
                        )
                    );
                }
            }
            else
            {
                if (!isPlatformCaller && callerScopedTenantId != found.TenantId.Value)
                {
                    return Result.Failure<ReportDocumentModel>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "You do not have access to this tenant's compliance report."
                        )
                    );
                }

                if (
                    permissionChecker is not null
                    && !await permissionChecker.CanAccessTenantAsync(found.TenantId.Value, ct)
                )
                {
                    return Result.Failure<ReportDocumentModel>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "You do not have access to this tenant's compliance report."
                        )
                    );
                }
            }

            if (!found.IsReady)
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Conflict(
                        "Report is not yet ready. Please wait for generation to complete."
                    )
                );
            }

            report = found;
        }
        else
        {
            var reportType = TryGetFilter(context.Filters, "reportType") ?? "ComplianceSummary";
            var regCode = TryGetFilter(context.Filters, "regulationCode");
            RegulationProfile? reg = null;
            if (!string.IsNullOrWhiteSpace(regCode))
            {
                reg = await regulationRepo.GetByCodeAsync(regCode.Trim().ToUpperInvariant(), ct);
            }

            report = new ComplianceReport
            {
                Id = Guid.NewGuid(),
                TenantId = callerScopedTenantId,
                ReportType = reportType,
                Title = Descriptor.TitleEn,
                RegulationProfileId = reg?.Id,
                RegulationProfile = reg,
                PeriodStart = context.FromUtc,
                PeriodEnd = context.ToUtc,
                IsReady = true,
                GeneratedAt = DateTime.UtcNow,
            };
        }

        var now = DateTime.UtcNow;
        var tenantIdEncrypted =
            report.TenantId is { } ownerTenantId && idEncryption is not null
                ? idEncryption.Encrypt(ownerTenantId)
                : (report.TenantId?.ToString("N") ?? string.Empty);

        var restrictedFields =
            await ComplianceReportExportRedactionHelper.ResolveRestrictedFieldsAsync(
                restrictedFieldsResolver,
                currentUser,
                ct
            );
        var projected = ComplianceReportExportRedactionHelper.Project(
            report,
            tenantIdEncrypted,
            now,
            restrictedFields
        );

        var actorDisplay = !string.IsNullOrWhiteSpace(currentUser.Username)
            ? currentUser.Username
            : currentUser.GetClaim("email");

        var model = await datasetBuilder.BuildForReportAsync(
            report,
            projected,
            locale: context.Locale,
            requestedFormat: context.RequestedFormat,
            generatedByDisplay: actorDisplay,
            maxRows: context.MaxRows,
            ct: ct
        );

        return Result.Success(model);
    }

    private bool TryResolveFilterReportId(
        IReadOnlyDictionary<string, string>? filters,
        out Guid reportId
    )
    {
        reportId = Guid.Empty;
        var raw = TryGetFilter(filters, "reportId");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (
            idEncryption is not null
            && idEncryption.TryDecrypt(raw) is { } decrypted
            && decrypted != Guid.Empty
        )
        {
            reportId = decrypted;
            return true;
        }

        return Guid.TryParse(raw, out reportId) && reportId != Guid.Empty;
    }

    private static string? TryGetFilter(IReadOnlyDictionary<string, string>? filters, string key)
    {
        if (filters is null)
        {
            return null;
        }

        foreach (var kv in filters)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }

        return null;
    }
}
