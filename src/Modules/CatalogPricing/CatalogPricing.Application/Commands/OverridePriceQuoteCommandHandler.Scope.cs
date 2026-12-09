using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Commands;

public sealed partial class OverridePriceQuoteCommandHandler
{
    private async Task<Result> AuthorizeQuoteScopeAsync(
        Guid tenantId,
        PriceQuote quote,
        CancellationToken ct
    )
    {
        var branchId = quote.BranchId;
        var siteId = quote.SiteId;
        var departmentId = quote.DepartmentId;
        var profileId = quote.FacilityResourceProfileId;

        if (quote.SchedulableResourceId is Guid resourceId)
        {
            if (_resources is null)
                return NotFound();

            var resource = await _resources.GetByIdAsync(tenantId, resourceId, ct);
            if (!resource.IsSuccess)
                return NotFound();

            profileId = resource.Value.FacilityResourceProfileId;
            return await _scope.EnsureCanAccessScopeAsync(
                tenantId,
                branchId,
                siteId,
                departmentId,
                profileId,
                resourceId,
                ct
            );
        }

        if (
            !branchId.HasValue
            && !siteId.HasValue
            && !departmentId.HasValue
            && _offerings is not null
        )
        {
            var offering = await _offerings.GetByIdAsync(quote.OfferingId, ct);
            if (offering is not null && !offering.IsDeleted && offering.TenantId == tenantId)
            {
                branchId ??= offering.BranchId;
                siteId ??= offering.SiteId;
                departmentId ??= offering.DepartmentId;
            }
        }

        return await _scope.EnsureCanAccessScopeAsync(
            tenantId,
            branchId,
            siteId,
            departmentId,
            profileId,
            schedulableResourceId: null,
            ct
        );
    }

    private Result NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, _l["pricing.quoteUnavailableForSnapshot"]);

    private static PriceQuoteOverrideResponse ToResponse(
        PriceQuoteOverride @override,
        IIdEncryptionService ids,
        bool wasReplay
    ) =>
        new(
            ids.Encrypt(@override.Id),
            ids.Encrypt(@override.PriceQuoteId),
            @override.OriginalGrandTotal,
            @override.AdjustmentAmount,
            @override.OverriddenGrandTotal,
            @override.Reason,
            @override.AppliedAtUtc,
            wasReplay
        );
}
