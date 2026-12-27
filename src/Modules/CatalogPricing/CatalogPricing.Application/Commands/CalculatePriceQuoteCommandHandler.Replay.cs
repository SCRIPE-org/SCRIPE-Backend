using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.PricingEngine;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;

namespace CatalogPricing.Application.Commands;

public sealed partial class CalculatePriceQuoteCommandHandler
{
    private Guid? Decrypt(string encryptedId) => _ids.TryDecrypt(encryptedId);

    private Guid? DecryptOptional(string? encryptedId, out bool invalidFormat)
    {
        if (encryptedId is null)
        {
            invalidFormat = false;
            return null;
        }

        var id = _ids.TryDecrypt(encryptedId);
        invalidFormat = !id.HasValue || id.Value == Guid.Empty;
        return id;
    }

    private async Task<Result<PriceQuoteResponse>> ReplayExistingQuoteAsync(
        PriceQuote existing,
        Guid tenantId,
        CalculatePriceQuoteCommand request,
        ParsedQuoteInputs parsed,
        CancellationToken ct
    )
    {
        if (existing.TenantId != tenantId || existing.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

        var offering = await _offerings.GetByIdAsync(existing.OfferingId, ct);
        if (
            offering is null
            || offering.IsDeleted
            || offering.TenantId != tenantId
            || offering.Status != OfferingStatus.Published
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        Guid? profileId = existing.FacilityResourceProfileId;
        if (existing.SchedulableResourceId.HasValue)
        {
            if (_resources is null)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

            var resource = await _resources.GetByIdAsync(
                tenantId,
                existing.SchedulableResourceId.Value,
                ct
            );
            if (!resource.IsSuccess || !resource.Value.IsPublished)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

            profileId = resource.Value.FacilityResourceProfileId;
        }

        var scoped = await _scope.EnsureCanAccessScopeAsync(
            tenantId,
            existing.BranchId,
            existing.SiteId,
            existing.DepartmentId,
            profileId,
            existing.SchedulableResourceId,
            ct
        );
        if (!scoped.IsSuccess)
            return scoped.Error;

        var contact = await _contacts.GetByIdAsync(tenantId, existing.ContactId, ct);
        if (!contact.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.contactNotFound"]);

        var branchMismatch = parsed.BranchId.HasValue
            ? existing.BranchId != parsed.BranchId
            : (!parsed.DepartmentId.HasValue && existing.BranchId != offering.BranchId);
        var siteMismatch = existing.SiteId != (parsed.SiteId ?? offering.SiteId);
        var departmentMismatch =
            existing.DepartmentId != (parsed.DepartmentId ?? offering.DepartmentId);

        if (
            existing.OfferingId != parsed.OfferingId
            || existing.SchedulableResourceId != parsed.ResourceId
            || existing.ContactId != parsed.ContactId
            || existing.Quantity != request.Quantity
            || existing.RequestedStartUtc != request.RequestedStartUtc
            || existing.RequestedEndUtc != request.RequestedEndUtc
            || !string.Equals(existing.CurrencyCode, parsed.CurrencyCode, StringComparison.Ordinal)
            || existing.ExpiresAtUtc != request.ExpiresAtUtc
            || branchMismatch
            || siteMismatch
            || departmentMismatch
            || !string.Equals(
                existing.SourceEntityTypeKey,
                parsed.SourceEntityTypeKey,
                StringComparison.OrdinalIgnoreCase
            )
            || existing.SourceEntityId != parsed.SourceEntityId
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.quoteIdempotencyMismatch"]
            );
        }

        var existingLines = await _quoteLines.GetByQuoteIdAsync(existing.Id, ct);
        return ToResponse(existing, existingLines, [], wasReplay: true);
    }

    private async Task<Result<decimal>> CalculateTaxAsync(
        Guid? taxCategoryId,
        decimal amount,
        string currency,
        CancellationToken ct
    )
    {
        if (!taxCategoryId.HasValue)
            return 0m;
        var tax = await _taxes.GetByIdAsync(taxCategoryId.Value, ct);
        if (tax is null || tax.IsDeleted || tax.Status != TaxCategoryStatus.Active)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.taxUnavailable"]);

        var taxAmount = tax.IsInclusive
            ? amount - (amount / (1m + tax.RatePercentage))
            : amount * tax.RatePercentage;
        return CurrencyPrecision.Round(taxAmount, currency);
    }

    private static IReadOnlyList<PriceQuoteLineResponse> BuildLines(
        PriceCalculation calculation,
        decimal taxAmount
    )
    {
        var lines = new List<PriceQuoteLineResponse>
        {
            new(
                "Calculated base charge",
                PriceQuoteLineType.BaseCharge,
                calculation.Subtotal!.Value,
                1
            ),
        };
        if (calculation.DiscountTotal!.Value > 0m)
        {
            lines.Add(
                new(
                    "Applied discount",
                    PriceQuoteLineType.Discount,
                    -calculation.DiscountTotal.Value,
                    lines.Count + 1
                )
            );
        }
        if (taxAmount != 0m)
            lines.Add(new("Configured tax", PriceQuoteLineType.Tax, taxAmount, lines.Count + 1));
        if (calculation.RoundingAdjustment!.Value != 0m)
        {
            lines.Add(
                new(
                    "Currency rounding adjustment",
                    PriceQuoteLineType.RoundingAdjustment,
                    calculation.RoundingAdjustment.Value,
                    lines.Count + 1
                )
            );
        }
        return lines;
    }

    private async Task<string> GenerateQuoteNumberAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"QTE-{_clock.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
            if (!await _quotes.QuoteNumberExistsAsync(candidate, ct))
                return candidate;
        }
        return $"QTE-{Guid.NewGuid():N}"[..26];
    }

    private PriceQuoteResponse ToResponse(
        PriceQuote quote,
        IReadOnlyList<PriceQuoteLine> lines,
        IReadOnlyList<PricingTraceEntry> trace,
        bool wasReplay
    ) =>
        ToResponse(
            quote,
            lines
                .Select(line => new PriceQuoteLineResponse(
                    line.Description,
                    line.LineType,
                    line.Amount,
                    line.SortOrder
                ))
                .ToArray(),
            trace,
            wasReplay
        );

    private PriceQuoteResponse ToResponse(
        PriceQuote quote,
        IReadOnlyList<PriceQuoteLineResponse> lines,
        IReadOnlyList<PricingTraceEntry> trace,
        bool wasReplay
    ) =>
        new(
            _ids.Encrypt(quote.Id),
            quote.QuoteNumber,
            _ids.Encrypt(quote.OfferingId),
            EncryptOptional(quote.SchedulableResourceId),
            _ids.Encrypt(quote.ContactId),
            quote.Quantity,
            quote.RequestedStartUtc,
            quote.RequestedEndUtc,
            quote.CurrencyCode,
            quote.SubtotalAmount,
            quote.DiscountAmount,
            quote.TaxAmount,
            quote.RoundingAdjustment,
            quote.GrandTotal,
            quote.Status,
            quote.ExpiresAtUtc,
            lines,
            trace
                .Select(item => new PriceQuoteTraceResponse(
                    item.Tier.ToString(),
                    item.Applied,
                    item.Reason,
                    item.Amount
                ))
                .ToArray(),
            wasReplay,
            EncryptOptional(quote.BranchId),
            EncryptOptional(quote.SiteId),
            EncryptOptional(quote.DepartmentId),
            quote.SourceEntityTypeKey,
            EncryptOptional(quote.SourceEntityId)
        );

    private string? EncryptOptional(Guid? id) => id.HasValue ? _ids.Encrypt(id.Value) : null;

    private sealed record ParsedQuoteInputs(
        Guid OfferingId,
        Guid? ResourceId,
        Guid ContactId,
        string CurrencyCode,
        Guid? BranchId,
        Guid? SiteId,
        Guid? DepartmentId,
        string? SourceEntityTypeKey,
        Guid? SourceEntityId
    );

    private sealed record ResolvedQuoteScope(
        Guid? BranchId,
        Guid? SiteId,
        Guid? DepartmentId,
        Guid? FacilityResourceProfileId
    );
}
