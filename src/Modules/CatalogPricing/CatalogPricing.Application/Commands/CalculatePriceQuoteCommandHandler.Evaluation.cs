using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.PricingEngine;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;

namespace CatalogPricing.Application.Commands;

public sealed partial class CalculatePriceQuoteCommandHandler
{
    private async Task<Result<ResolvedQuoteScope>> ValidateTargetAndScopeAsync(
        Guid tenantId,
        Offering offering,
        CalculatePriceQuoteCommand request,
        ParsedQuoteInputs parsed,
        CancellationToken ct
    )
    {
        var rental = await _rentals.GetByOfferingIdAsync(offering.Id, ct);
        Guid? profileId = null;

        if (parsed.ResourceId.HasValue)
        {
            if (rental is null || rental.IsDeleted || rental.ResourceId != parsed.ResourceId.Value)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

            if (_resources is null)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

            var resource = await _resources.GetByIdAsync(tenantId, parsed.ResourceId.Value, ct);
            if (!resource.IsSuccess || !resource.Value.IsPublished)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

            var durationMinutes = (
                request.RequestedEndUtc - request.RequestedStartUtc
            ).TotalMinutes;
            if (
                (
                    rental.MinDurationMinutes.HasValue
                    && durationMinutes < rental.MinDurationMinutes.Value
                )
                || (
                    rental.MaxDurationMinutes.HasValue
                    && durationMinutes > rental.MaxDurationMinutes.Value
                )
                || (
                    rental.IncrementMinutes.HasValue
                    && durationMinutes % rental.IncrementMinutes.Value != 0
                )
            )
            {
                return Error.Validation(ErrorCodes.Range, _l["pricing.rentalDurationInvalid"]);
            }

            profileId = resource.Value.FacilityResourceProfileId;
        }
        else if (rental is not null && !rental.IsDeleted)
        {
            return Error.Validation(
                ErrorCodes.Required,
                _l["pricing.resourceRequiredForRentalOffering"]
            );
        }

        if (
            (
                offering.BranchId.HasValue
                && parsed.BranchId.HasValue
                && offering.BranchId != parsed.BranchId
            )
            || (
                offering.SiteId.HasValue
                && parsed.SiteId.HasValue
                && offering.SiteId != parsed.SiteId
            )
            || (
                offering.DepartmentId.HasValue
                && parsed.DepartmentId.HasValue
                && offering.DepartmentId != parsed.DepartmentId
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        var effectiveBranchId = parsed.BranchId ?? offering.BranchId;
        var effectiveSiteId = parsed.SiteId ?? offering.SiteId;
        var effectiveDeptId = parsed.DepartmentId ?? offering.DepartmentId;

        if (parsed.BranchId.HasValue && !offering.BranchId.HasValue)
        {
            if (
                _branches is null
                || !(await _branches.GetByIdAsync(tenantId, parsed.BranchId.Value, ct)).IsSuccess
            )
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        if (parsed.SiteId.HasValue && !offering.SiteId.HasValue)
        {
            if (
                _sites is null
                || !(await _sites.GetByIdAsync(tenantId, parsed.SiteId.Value, ct)).IsSuccess
            )
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        if (parsed.DepartmentId.HasValue && !offering.DepartmentId.HasValue)
        {
            if (_departments is null)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            var dept = await _departments.GetByIdAsync(tenantId, parsed.DepartmentId.Value, ct);
            if (!dept.IsSuccess)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            if (effectiveBranchId.HasValue && dept.Value.BranchId != effectiveBranchId.Value)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            effectiveBranchId ??= dept.Value.BranchId;
        }

        var scoped = await _scope.EnsureCanAccessScopeAsync(
            tenantId,
            effectiveBranchId,
            effectiveSiteId,
            effectiveDeptId,
            profileId,
            parsed.ResourceId,
            ct
        );
        if (!scoped.IsSuccess)
            return scoped.Error;

        return new ResolvedQuoteScope(
            effectiveBranchId,
            effectiveSiteId,
            effectiveDeptId,
            profileId
        );
    }

    private async Task<
        Result<(
            PriceCalculation Calculation,
            decimal TaxAmount,
            IReadOnlyList<PriceQuoteLineResponse> Lines
        )>
    > EvaluateQuoteAsync(
        Guid tenantId,
        Offering offering,
        CalculatePriceQuoteCommand request,
        ParsedQuoteInputs parsed,
        CancellationToken ct
    )
    {
        var rules = await _rules.GetByOfferingIdAsync(offering.Id, ct);
        var discounts = await _discounts.GetByOfferingIdAsync(offering.Id, ct);

        var candidateRules = await PreparePricingRulesAsync(tenantId, rules, ct);
        if (!candidateRules.IsSuccess)
            return candidateRules.Error;

        var candidateDiscounts = await PrepareDiscountRulesAsync(tenantId, discounts, ct);
        if (!candidateDiscounts.IsSuccess)
            return candidateDiscounts.Error;

        var pricingRequest = new PricingRequest(
            offering.Id,
            parsed.ContactId,
            request.Quantity,
            new TimeInterval(request.RequestedStartUtc, request.RequestedEndUtc),
            parsed.CurrencyCode,
            _clock.UtcNow
        );
        var agreements = (
            await _agreements.GetByContactAndOfferingAsync(parsed.ContactId, offering.Id, ct)
        )
            .Where(rate => !rate.IsDeleted)
            .Select(rate => new CandidateAgreementRate(
                rate.Id,
                rate.OfferingId,
                rate.ContactId,
                rate.UnitPrice,
                rate.CurrencyCode,
                rate.EffectiveFromUtc,
                rate.EffectiveToUtc
            ))
            .ToArray();
        var priceBooks = (
            await _entries.GetEffectiveByOfferingAsync(offering.Id, _clock.UtcNow, ct)
        )
            .Select(entry => new CandidatePriceBook(
                entry.PriceBookId,
                entry.PriceBookVersionId,
                entry.OfferingId,
                entry.Priority,
                entry.UnitPrice,
                entry.CurrencyCode,
                entry.EffectiveFromUtc,
                entry.EffectiveToUtc
            ))
            .ToArray();

        var calculation = PricingEvaluator.Evaluate(
            pricingRequest,
            agreements,
            candidateRules.Value,
            priceBooks,
            candidateDiscounts.Value
        );
        if (!calculation.IsPriced)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.noApplicablePrice"]);

        var tax = await CalculateTaxAsync(
            offering.TaxCategoryId,
            calculation.Amount!.Value,
            parsed.CurrencyCode,
            ct
        );
        if (!tax.IsSuccess)
            return tax.Error;

        return (calculation, tax.Value, BuildLines(calculation, tax.Value));
    }
}
