using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Infrastructure.Reporting;

/// <summary>
/// Canonical <see cref="IReportDatasetProvider"/> for <c>entitlements.subscriptions</c>,
/// using bounded <c>AsNoTracking()</c> queries, currency normalization, and FLS scrubbing.
/// </summary>
public sealed class EntitlementsSubscriptionsReportDatasetProvider : IReportDatasetProvider
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public EntitlementsSubscriptionsReportDatasetProvider(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        ICurrencyExchangeService exchangeService,
        ICurrentUser currentUser,
        IPermissionChecker? permissionChecker = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _exchangeService = exchangeService;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: EntitlementsReportModelBuilder.SubscriptionsReportKey,
            OwningModule: "Entitlements",
            TitleEn: "Subscriptions & Revenue Report",
            TitleAr: "تقرير الاشتراكات والإيرادات",
            DescriptionEn: "Subscription lifecycle inventory, MRR, gross/net revenue, refunds, and edition distribution.",
            DescriptionAr: "جرد دورة حياة الاشتراكات، والإيراد الشهري المتكرر، وإجمالي وصافي الإيرادات، والمرتجعات، وتوزيع الإصدارات.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "Entitlements.Enabled",
            RequiredPermission: "subscriptions.view",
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

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("subscriptions.view")
        )
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: subscriptions.view."
                )
            );
        }

        var statusFilter = GetFilter(context.Filters, "status", "statusFilter");
        var typeFilter = GetFilter(context.Filters, "type", "typeFilter");
        var editionFilter = GetFilter(context.Filters, "edition", "editionFilter");
        var displayCurrency = GetFilter(context.Filters, "currency", "displayCurrency");
        int? expiringInDays = int.TryParse(
            GetFilter(context.Filters, "expiringInDays"),
            out var days
        )
            ? days
            : null;

        var isTenantScoped =
            _currentUser.ClaimTenantId.HasValue
            || _currentUser.EffectiveTenantId.HasValue
            || _currentUser.IsMembershipContext;

        Entitlements.Application.DTOs.SubscriptionExportData exportData;
        if (isTenantScoped || context.TenantId != Guid.Empty)
        {
            var targetTenantId =
                context.TenantId != Guid.Empty
                    ? context.TenantId
                    : (_currentUser.EffectiveTenantId ?? Guid.Empty);

            if (targetTenantId == Guid.Empty)
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Tenant context is required for scoped subscription reports."
                    )
                );
            }

            if (
                _permissionChecker is not null
                && !await _permissionChecker.CanAccessTenantAsync(targetTenantId, ct)
            )
            {
                return Result.Failure<ReportDocumentModel>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have access to this tenant's subscription report."
                    )
                );
            }

            if (!_currentUser.IsSystemProtectedAdmin)
            {
                var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
                if (internalIds.Contains(targetTenantId))
                {
                    return Result.Failure<ReportDocumentModel>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "Internal platform tenant subscription reports are restricted."
                        )
                    );
                }
            }

            exportData = await SubscriptionExportDataBuilder.BuildForTenantAsync(
                targetTenantId,
                _subscriptionRepo,
                _tenantInfoResolver,
                _exchangeService,
                _currentUser,
                _restrictedFieldsResolver,
                statusFilter,
                typeFilter,
                editionFilter,
                displayCurrency,
                context.FromUtc,
                context.ToUtc,
                expiringInDays,
                context.MaxRows,
                ct
            );
        }
        else
        {
            exportData = await SubscriptionExportDataBuilder.BuildCommercialAsync(
                _subscriptionRepo,
                _tenantInfoResolver,
                _exchangeService,
                _currentUser,
                _restrictedFieldsResolver,
                statusFilter,
                typeFilter,
                editionFilter,
                displayCurrency,
                context.FromUtc,
                context.ToUtc,
                expiringInDays,
                context.MaxRows,
                ct
            );
        }

        var forTabular =
            context.RequestedFormat is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv;
        var model = EntitlementsReportModelBuilder.BuildSubscriptionsReportModel(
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
}
