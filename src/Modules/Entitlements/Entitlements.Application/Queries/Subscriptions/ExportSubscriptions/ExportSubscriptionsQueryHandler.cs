using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;

/// <summary>
/// Handler for ExportSubscriptionsQuery — builds bounded subscription export datasets and
/// delegates rendering to <see cref="IDocumentGenerationService"/>.
/// Supports comprehensive filters: status, type, edition, date range, expiring-soon.
/// </summary>
public sealed class ExportSubscriptionsQueryHandler
    : IRequestHandler<ExportSubscriptionsQuery, Result<ExportResult>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public ExportSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        IDocumentGenerationService documentGenerationService,
        ICurrentUser currentUser,
        ICurrencyExchangeService exchangeService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _documentGenerationService = documentGenerationService;
        _currentUser = currentUser;
        _exchangeService = exchangeService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");
        }

        if (
            _currentUser.ClaimTenantId.HasValue
            || _currentUser.EffectiveTenantId.HasValue
            || _currentUser.IsMembershipContext
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("subscriptions.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Exporting all tenant subscriptions requires a platform-scoped administrator context."
            );
        }

        var format = (request.Format ?? "excel").Trim().ToLowerInvariant();
        if (format is not ("csv" or "excel" or "xlsx" or "pdf"))
        {
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );
        }

        var exportData = await SubscriptionExportDataBuilder.BuildCommercialAsync(
            _subscriptionRepo,
            _tenantInfoResolver,
            _exchangeService,
            _currentUser,
            _restrictedFieldsResolver,
            request.StatusFilter,
            request.TypeFilter,
            request.EditionFilter,
            request.DisplayCurrency,
            request.DateFrom,
            request.DateTo,
            request.ExpiringInDays,
            SubscriptionExportDataBuilder.DefaultMaxRows,
            ct
        );

        var (docFormat, contentType, ext) = format switch
        {
            "excel" or "xlsx" => (
                CoreDocumentFormat.Xlsx,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "xlsx"
            ),
            "pdf" => (CoreDocumentFormat.Pdf, "application/pdf", "pdf"),
            _ => (CoreDocumentFormat.Csv, "text/csv", "csv"),
        };

        var locale = ResolveLocale(_currentUser);
        var model = EntitlementsReportModelBuilder.BuildSubscriptionsReportModel(
            exportData,
            locale,
            forTabularExport: docFormat == CoreDocumentFormat.Csv
        );

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var generated = await _documentGenerationService.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: Guid.Empty,
                Locale: locale,
                Model: model,
                Format: docFormat,
                FileNameOverride: $"subscriptions-export-{timestamp}.{ext}",
                PreferTenantBranding: false
            ),
            ct
        );

        if (generated.IsFailure)
        {
            return Result.Failure<ExportResult>(generated.Error);
        }

        return new ExportResult(generated.Value.Content, contentType, generated.Value.FileName);
    }

    private static string ResolveLocale(ICurrentUser currentUser)
    {
        if (
            !string.IsNullOrWhiteSpace(currentUser.Language)
            && currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "ar";
        }

        return "en";
    }
}
