using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Identity.Application.Services;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Identity.Infrastructure.Reporting;

/// <summary>
/// Canonical <see cref="IReportDatasetProvider"/> for <c>identity.audit-logs</c>,
/// supplying bounded <c>AsNoTracking()</c> audit trail, overview, analytics, and security telemetry
/// under <see cref="IDataScopeService"/> tenant boundaries and FLS scrubbing.
/// </summary>
public sealed class IdentityAuditReportDatasetProvider : IReportDatasetProvider
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public IdentityAuditReportDatasetProvider(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: AuditReportModelBuilder.AuditLogsReportKey,
            OwningModule: "Identity",
            TitleEn: "Audit Trail & Security Telemetry Report",
            TitleAr: "تقرير سجل التدقيق والقياس الأمني",
            DescriptionEn: "Audited security and activity logs with event distributions, daily activity trends, top actors/IPs, and FLS protection.",
            DescriptionAr: "سجلات التدقيق والنشاط الأمني مع توزيع الأحداث والنشاط اليومي وأكثر المستخدمين وعناوين IP نشاطاً وحماية أمان الحقول.",
            ArtifactClass: DocumentArtifactClass.OperationalReport,
            RequiredFeature: "Identity.Audit.Export.Enabled",
            RequiredPermission: "audit.export",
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

        if (!_currentUser.IsAuthenticated)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );
        }

        var scope = ParseScope(GetFilter(context.Filters, "scope"));
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (!_currentUser.HasPermission("audit.export"))
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Missing required permission: audit.export."
                    )
                );
            }

            if (
                scope
                    is AuditReportModelBuilder.AuditReportScope.Overview
                        or AuditReportModelBuilder.AuditReportScope.Analytics
                && !_currentUser.HasPermission("dashboard.view")
            )
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Missing required permission: dashboard.view."
                    )
                );
            }

            if (
                scope == AuditReportModelBuilder.AuditReportScope.Security
                && !_currentUser.HasPermission("security.view")
            )
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Missing required permission: security.view."
                    )
                );
            }
        }

        var auditTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "audit.export",
            ct
        );
        var scopedTenantIds = auditTenantIds;

        if (
            scope
            is AuditReportModelBuilder.AuditReportScope.Overview
                or AuditReportModelBuilder.AuditReportScope.Analytics
        )
        {
            var dashTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "dashboard.view",
                ct
            );
            scopedTenantIds = AuditExportRedactionHelper.IntersectTenantScopes(
                dashTenantIds,
                auditTenantIds
            );
        }
        else if (scope == AuditReportModelBuilder.AuditReportScope.Security)
        {
            var securityTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "security.view",
                ct
            );
            scopedTenantIds = AuditExportRedactionHelper.IntersectTenantScopes(
                securityTenantIds,
                auditTenantIds
            );
        }

        if (context.TenantId != Guid.Empty)
        {
            scopedTenantIds = AuditExportRedactionHelper.IntersectTenantScopes(
                scopedTenantIds,
                [context.TenantId]
            );
        }

        bool? isSuccess = bool.TryParse(GetFilter(context.Filters, "isSuccess"), out var ok)
            ? ok
            : null;

        var exportData = await AuditExportDataBuilder.BuildAsync(
            _auditLogRepository,
            scopedTenantIds,
            scope,
            _currentUser,
            _restrictedFieldsResolver,
            eventType: GetFilter(context.Filters, "eventType"),
            username: GetFilter(context.Filters, "username"),
            entityType: GetFilter(context.Filters, "entityType"),
            search: context.Search,
            correlationId: GetFilter(context.Filters, "correlationId"),
            dateFrom: context.FromUtc,
            dateTo: context.ToUtc,
            isSuccess: isSuccess,
            maxRows: context.MaxRows,
            ct: ct
        );

        var forTabular =
            context.RequestedFormat is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv;
        var model = AuditReportModelBuilder.Build(
            exportData,
            scope,
            context.Locale,
            forTabular,
            context.ScopeSummaryEn,
            context.ScopeSummaryAr
        );

        return Result.Success(model);
    }

    private static AuditReportModelBuilder.AuditReportScope ParseScope(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "overview" => AuditReportModelBuilder.AuditReportScope.Overview,
            "analytics" => AuditReportModelBuilder.AuditReportScope.Analytics,
            "security" => AuditReportModelBuilder.AuditReportScope.Security,
            _ => AuditReportModelBuilder.AuditReportScope.Audit,
        };

    private static string? GetFilter(IReadOnlyDictionary<string, string>? filters, string key) =>
        filters is not null
        && filters.TryGetValue(key, out var value)
        && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;
}
