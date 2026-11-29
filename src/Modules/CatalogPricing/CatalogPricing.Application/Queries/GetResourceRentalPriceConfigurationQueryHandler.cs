using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Queries;

/// <summary>
/// Reads the configured commercial facts only after RSB resource ownership and Facility/Identity
/// operational scope have been established. The query never derives a rate from quote history.
/// </summary>
public sealed class GetResourceRentalPriceConfigurationQueryHandler(
    IResourceRentalOfferingRepository rentals,
    IOfferingRepository offerings,
    IPriceBookRepository priceBooks,
    IPriceBookVersionRepository priceBookVersions,
    IPriceEntryRepository priceEntries,
    ISchedulableResourceReader resources,
    CatalogPricingOperationalScopeGuard scope,
    ICurrentUser currentUser,
    IIdEncryptionService ids,
    ILocalizer localizer
)
    : IRequestHandler<
        GetResourceRentalPriceConfigurationQuery,
        Result<ResourceRentalPriceConfigurationDetailResponse>
    >
{
    private const string Permission = "catalog-pricing.view-commercials.view";

    public async Task<Result<ResourceRentalPriceConfigurationDetailResponse>> Handle(
        GetResourceRentalPriceConfigurationQuery request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                localizer["pricing.tenantRequired"]
            );
        if (!currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                localizer["pricing.commercialViewPermissionDenied"]
            );

        var resourceId = ids.TryDecrypt(request.SchedulableResourceId);
        if (!resourceId.HasValue || resourceId.Value == Guid.Empty)
            return NotFound();

        var resource = await resources.GetByIdAsync(tenantId.Value, resourceId.Value, ct);
        if (
            !resource.IsSuccess
            || !resource.Value.IsPublished
            || !(
                await scope.EnsureCanAccessAsync(
                    tenantId.Value,
                    resource.Value.FacilityResourceProfileId,
                    ct
                )
            ).IsSuccess
        )
        {
            return NotFound();
        }

        var configuredRentals = (await rentals.GetByResourceIdAsync(resourceId.Value, ct))
            .Where(rental => rental.PriceBookId.HasValue)
            .ToArray();
        if (configuredRentals.Length != 1)
            return configuredRentals.Length == 0
                ? NotFound()
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    localizer["pricing.configurationAmbiguous"]
                );

        var rental = configuredRentals[0];
        var offering = await offerings.GetByIdAsync(rental.OfferingId, ct);
        var priceBook = await priceBooks.GetByIdAsync(rental.PriceBookId!.Value, ct);
        if (
            offering is null
            || offering.TenantId != tenantId.Value
            || offering.Status != OfferingStatus.Published
            || priceBook is null
            || priceBook.TenantId != tenantId.Value
            || priceBook.Status != PriceBookStatus.Active
        )
        {
            return NotFound();
        }

        var version = (await priceBookVersions.GetByPriceBookIdAsync(priceBook.Id, ct))
            .Where(item => item.Status == PriceBookVersionStatus.Published)
            .OrderByDescending(item => item.VersionNumber)
            .FirstOrDefault();
        if (version is null)
            return NotFound();
        var entry = await priceEntries.GetByVersionAndOfferingAsync(version.Id, offering.Id, ct);
        if (entry is null || entry.TenantId != tenantId.Value)
            return NotFound();

        return new ResourceRentalPriceConfigurationDetailResponse(
            ids.Encrypt(rental.Id),
            ids.Encrypt(rental.ResourceId),
            ids.Encrypt(offering.Id),
            ids.Encrypt(priceBook.Id),
            ids.Encrypt(version.Id),
            offering.Name,
            entry.CurrencyCode,
            entry.UnitPrice,
            version.EffectiveFromUtc,
            rental.MinDurationMinutes,
            rental.MaxDurationMinutes,
            rental.IncrementMinutes,
            offering.TaxCategoryId.HasValue ? ids.Encrypt(offering.TaxCategoryId.Value) : null
        );
    }

    private Result<ResourceRentalPriceConfigurationDetailResponse> NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, localizer["pricing.configurationNotFound"]);
}
