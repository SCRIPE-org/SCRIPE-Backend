using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;

/// <summary>
/// Handler for GenerateSubscriptionReceiptQuery — gathers subscription + override data
/// and generates a synchronous branded PDF receipt via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class GenerateSubscriptionReceiptQueryHandler
    : IRequestHandler<GenerateSubscriptionReceiptQuery, Result<ExportResult>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GenerateSubscriptionReceiptQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IFeatureOverrideRepository overrideRepo,
        ITenantInfoResolver tenantInfoResolver,
        IDocumentGenerationService documentGenerationService,
        ICurrencyExchangeService exchangeService,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IPermissionChecker? permissionChecker = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _overrideRepo = overrideRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _documentGenerationService = documentGenerationService;
        _exchangeService = exchangeService;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<ExportResult>> Handle(
        GenerateSubscriptionReceiptQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");
        }

        if (
            _currentUser.IsMembershipContext
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("subscriptions.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Missing required permission: subscriptions.view."
            );
        }

        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");
        }

        var tenantId = decryptedTenantId.Value;

        if (
            (
                _currentUser.EffectiveTenantId.HasValue
                && _currentUser.EffectiveTenantId.Value != tenantId
            )
            || (_currentUser.ClaimTenantId.HasValue && _currentUser.ClaimTenantId.Value != tenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to generate receipts for this tenant."
            );
        }

        if (
            _permissionChecker is not null
            && !await _permissionChecker.CanAccessTenantAsync(tenantId, ct)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to generate receipts for this tenant."
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            if (internalIds.Contains(tenantId))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Internal platform tenant receipts are restricted."
                );
            }
        }

        var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var subscription = allSubs.FirstOrDefault();
        if (subscription == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "No subscription found for this tenant.");
        }

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        if (tenantInfo == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found.");
        }

        var overrides = await _overrideRepo.GetByTenantAsync(tenantId, ct);

        var editionFeatureMap = new Dictionary<Guid, string>();
        if (subscription.Edition?.Features != null)
        {
            foreach (var ef in subscription.Edition.Features.Where(f => !f.IsDeleted))
            {
                editionFeatureMap[ef.FeatureId] = ef.Value;
            }
        }

        var billingCurrency = subscription.Currency;
        var overrideLineItems = new List<OverrideCostLineItem>();

        foreach (var ov in overrides)
        {
            if (ov.CostAdjustment == null)
            {
                continue;
            }

            var costUsd = ov.CostAdjustment.AmountUsd;
            var costInCurrency =
                billingCurrency == Currency.USD
                    ? costUsd
                    : await _exchangeService.ConvertAsync(costUsd, Currency.USD, billingCurrency);

            editionFeatureMap.TryGetValue(ov.FeatureId, out var originalValue);

            overrideLineItems.Add(
                new OverrideCostLineItem(
                    FeatureName: ov.Feature?.Name ?? "Unknown",
                    OriginalValue: originalValue ?? "—",
                    OverrideValue: ov.Value,
                    CostAmountUsd: costUsd,
                    CostInBillingCurrency: Math.Round(costInCurrency, 2),
                    Reason: ov.CostAdjustment.Reason
                )
            );
        }

        var overrideSubtotal = overrideLineItems.Sum(i => i.CostInBillingCurrency);
        var grandTotal =
            subscription.BaseAmount + overrideSubtotal - subscription.PromotionDiscount;
        var grandTotalUsd =
            subscription.Currency == Currency.USD
                ? grandTotal
                : await _exchangeService.ConvertAsync(
                    grandTotal,
                    subscription.Currency,
                    Currency.USD
                );

        var receiptData = new SubscriptionReceiptData
        {
            TenantName = tenantInfo.Name,
            TenantCode = tenantInfo.Code,
            EditionName = subscription.Edition?.Name ?? "Unknown",
            Type = subscription.Type.ToString(),
            Status = subscription.Status.ToString(),
            Currency = billingCurrency.ToString(),
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            BaseAmount = subscription.BaseAmount,
            OverrideLineItems = overrideLineItems,
            OverrideSubtotal = overrideSubtotal,
            PromotionName = subscription.AppliedPromotionName,
            PromotionDiscount = subscription.PromotionDiscount,
            TotalAmount = grandTotal,
            TotalAmountUsd = Math.Round(grandTotalUsd, 2),
            ExchangeRateToUsd = subscription.ExchangeRateToUsd,
            RefundType = subscription.RefundType.ToString(),
            RefundAmount = subscription.RefundAmount,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
        };

        var restrictedFields = await SubscriptionExportRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            _currentUser,
            ct
        );
        receiptData = SubscriptionExportRedactionHelper.ScrubReceipt(receiptData, restrictedFields);

        var locale =
            !string.IsNullOrWhiteSpace(_currentUser.Language)
            && _currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
                ? "ar"
                : "en";

        var model = EntitlementsTransactionalDocumentMapper.BuildSubscriptionReceiptModel(
            receiptData,
            restrictedFields,
            locale
        );

        var tenantSlug = SubscriptionExportRedactionHelper.IsTenantCodeRestricted(restrictedFields)
            ? "redacted"
            : tenantInfo.Code.Replace(" ", "-");
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        var generated = await _documentGenerationService.GenerateTransactionalDocumentAsync(
            new TransactionalDocumentRequest(
                TenantId: tenantId,
                Locale: locale,
                Model: model,
                Format: CoreDocumentFormat.Pdf,
                FileNameOverride: $"subscription-receipt-{tenantSlug}-{timestamp}.pdf",
                PreferTenantBranding: true
            ),
            ct
        );

        if (generated.IsFailure)
        {
            return Result.Failure<ExportResult>(generated.Error);
        }

        return new ExportResult(
            generated.Value.Content,
            "application/pdf",
            generated.Value.FileName
        );
    }
}
