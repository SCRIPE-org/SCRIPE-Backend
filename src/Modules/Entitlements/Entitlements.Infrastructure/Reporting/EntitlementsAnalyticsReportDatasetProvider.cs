using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Infrastructure.Reporting;

/// <summary>
/// Canonical <see cref="IReportDatasetProvider"/> for <c>entitlements.analytics</c>,
/// supplying bounded <c>AsNoTracking()</c> snapshot KPIs, MRR movements, and FLS-redacted health scores.
/// </summary>
public sealed class EntitlementsAnalyticsReportDatasetProvider : IReportDatasetProvider
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public EntitlementsAnalyticsReportDatasetProvider(
        IAnalyticsSnapshotRepository snapshotRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IPermissionChecker permissionChecker,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _snapshotRepo = snapshotRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: EntitlementsReportModelBuilder.AnalyticsReportKey,
            OwningModule: "Entitlements",
            TitleEn: "Revenue Analytics & MRR Movement Report",
            TitleAr: "تقرير تحليلات الإيرادات وحركة الإيراد الشهري",
            DescriptionEn: "MRR/ARR executive KPIs, trial conversion, churn, net revenue retention, and monthly MRR movement.",
            DescriptionAr: "مؤشرات الأداء التنفيذية للإيراد الشهري والسنوي المتكرر، وتحويل الفترات التجريبية، ومعدل الفقد، والاحتفاظ بصافي الإيرادات.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "Entitlements.Enabled",
            RequiredPermission: "revenue_analytics.export",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            ],
            DefaultOrientation: DocumentOrientation.Landscape,
            EstimatedMaxSyncRows: 500
        );

    public async Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        Guid? targetTenantId = null;
        var encryptedTenant = GetFilter(context.Filters, "tenantId");
        if (!string.IsNullOrWhiteSpace(encryptedTenant))
        {
            var decrypted = _idEncryption.TryDecrypt(encryptedTenant);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Result.Failure<ReportDocumentModel>(Error.NotFound("Tenant not found."));
            }

            targetTenantId = decrypted.Value;
        }
        else
        {
            var callerTenant = _permissionChecker.GetCurrentTenantId();
            if (callerTenant.HasValue && callerTenant.Value != Guid.Empty)
            {
                targetTenantId = callerTenant.Value;
            }
            else if (context.TenantId != Guid.Empty)
            {
                targetTenantId = context.TenantId;
            }
        }

        if (targetTenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(targetTenantId.Value, ct))
            {
                return Result.Failure<ReportDocumentModel>(Error.NotFound("Tenant not found."));
            }
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var includeMrr = ParseBool(
            GetFilter(context.Filters, "includeMrrMovement"),
            defaultValue: true
        );
        var includeHealth = ParseBool(
            GetFilter(context.Filters, "includeHealth"),
            defaultValue: false
        );
        var currency = GetFilter(context.Filters, "currency");

        var exportData = await AnalyticsExportDataBuilder.BuildAsync(
            _snapshotRepo,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver,
            targetTenantId,
            context.FromUtc,
            context.ToUtc,
            currency,
            includeMrr,
            includeHealth,
            ct: ct
        );

        var forTabular =
            context.RequestedFormat is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv;
        var model = EntitlementsReportModelBuilder.BuildAnalyticsReportModel(
            exportData,
            context.Locale,
            forTabular,
            context.ScopeSummaryEn,
            context.ScopeSummaryAr
        );

        return Result.Success(model);
    }

    private static string? GetFilter(
        IReadOnlyDictionary<string, string>? filters,
        params string[] keys
    )
    {
        if (filters is null)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (filters.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static bool ParseBool(string? raw, bool defaultValue) =>
        bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
}
