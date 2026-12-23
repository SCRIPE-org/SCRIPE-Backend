using AstraFlow.Mediator;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Queries;

/// <summary>
/// Reads the configured commercial facts after Venue resource ownership and operational scope
/// have been established, failing closed if the Venue resource adapter is absent.
/// </summary>
public sealed class GetResourceRentalPriceConfigurationQueryHandler
    : IRequestHandler<
        GetResourceRentalPriceConfigurationQuery,
        Result<ResourceRentalPriceConfigurationDetailResponse>
    >
{
    private const string Permission = "catalog-pricing.view-commercials.view";

    private readonly IResourceRentalOfferingRepository _rentals;
    private readonly IOfferingRepository _offerings;
    private readonly IPriceBookRepository _priceBooks;
    private readonly IPriceBookVersionRepository _priceBookVersions;
    private readonly IPriceEntryRepository _priceEntries;
    private readonly ISchedulableResourceReader? _resources;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;

    [ActivatorUtilitiesConstructor]
    public GetResourceRentalPriceConfigurationQueryHandler(
        IResourceRentalOfferingRepository rentals,
        IOfferingRepository offerings,
        IPriceBookRepository priceBooks,
        IPriceBookVersionRepository priceBookVersions,
        IPriceEntryRepository priceEntries,
        CatalogPricingOperationalScopeGuard scope,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ISchedulableResourceReader? resources = null
    )
    {
        _rentals = rentals;
        _offerings = offerings;
        _priceBooks = priceBooks;
        _priceBookVersions = priceBookVersions;
        _priceEntries = priceEntries;
        _scope = scope;
        _currentUser = currentUser;
        _ids = ids;
        _l = localizer;
        _resources = resources;
    }

    /// <summary>Compatibility constructor for existing unit test suites.</summary>
    public GetResourceRentalPriceConfigurationQueryHandler(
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
        : this(
            rentals,
            offerings,
            priceBooks,
            priceBookVersions,
            priceEntries,
            scope,
            currentUser,
            ids,
            localizer,
            resources
        ) { }

    public async Task<Result<ResourceRentalPriceConfigurationDetailResponse>> Handle(
        GetResourceRentalPriceConfigurationQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["pricing.commercialViewPermissionDenied"]
            );

        var resourceId = _ids.TryDecrypt(request.SchedulableResourceId);
        if (!resourceId.HasValue || resourceId.Value == Guid.Empty)
            return NotFound();

        if (_resources is null)
        {
            return Error.ServiceUnavailable(
                ErrorCodes.ServiceUnavailable,
                _l["pricing.resourceReaderUnavailable"]
            );
        }

        var resource = await _resources.GetByIdAsync(tenantId.Value, resourceId.Value, ct);
        if (!resource.IsSuccess)
        {
            return resource.Error.Type == ErrorType.NotFound
                ? NotFound()
                : Result.Failure<ResourceRentalPriceConfigurationDetailResponse>(resource.Error);
        }

        var scopeCheck = await _scope.EnsureCanAccessAsync(
            tenantId.Value,
            resource.Value.FacilityResourceProfileId,
            resource.Value.SchedulableResourceId,
            ct
        );
        if (!scopeCheck.IsSuccess)
            return NotFound();

        var encryptedResourceId = _ids.Encrypt(resource.Value.SchedulableResourceId);
        if (!resource.Value.IsPublished)
            return ResourceRentalPriceConfigurationDetailResponse.Unconfigured(encryptedResourceId);

        var configuredRentals = (await _rentals.GetByResourceIdAsync(resourceId.Value, ct))
            .Where(rental => rental.PriceBookId.HasValue)
            .ToArray();
        if (configuredRentals.Length == 0)
            return ResourceRentalPriceConfigurationDetailResponse.Unconfigured(encryptedResourceId);
        if (configuredRentals.Length > 1)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.configurationAmbiguous"]
            );

        var rental = configuredRentals[0];
        var offering = await _offerings.GetByIdAsync(rental.OfferingId, ct);
        var priceBook = await _priceBooks.GetByIdAsync(rental.PriceBookId!.Value, ct);
        if (
            offering is null
            || offering.TenantId != tenantId.Value
            || offering.Status != OfferingStatus.Published
            || priceBook is null
            || priceBook.TenantId != tenantId.Value
            || priceBook.Status != PriceBookStatus.Active
        )
        {
            return ResourceRentalPriceConfigurationDetailResponse.Unconfigured(encryptedResourceId);
        }

        var version = (await _priceBookVersions.GetByPriceBookIdAsync(priceBook.Id, ct))
            .Where(item => item.Status == PriceBookVersionStatus.Published)
            .OrderByDescending(item => item.VersionNumber)
            .FirstOrDefault();
        if (version is null)
            return ResourceRentalPriceConfigurationDetailResponse.Unconfigured(encryptedResourceId);
        var entry = await _priceEntries.GetByVersionAndOfferingAsync(version.Id, offering.Id, ct);
        if (entry is null || entry.TenantId != tenantId.Value)
            return ResourceRentalPriceConfigurationDetailResponse.Unconfigured(encryptedResourceId);

        var normalizedCurrency = entry.CurrencyCode?.Trim().ToUpperInvariant();
        if (
            string.IsNullOrWhiteSpace(normalizedCurrency)
            || normalizedCurrency.Length != 3
            || !normalizedCurrency.All(char.IsLetter)
        )
        {
            return Error.Problem(
                ErrorCodes.ValidationFailed,
                _l["pricing.configurationInvalidCurrency"]
            );
        }

        return new ResourceRentalPriceConfigurationDetailResponse(
            Configured: true,
            _ids.Encrypt(rental.Id),
            _ids.Encrypt(rental.ResourceId),
            _ids.Encrypt(offering.Id),
            _ids.Encrypt(priceBook.Id),
            _ids.Encrypt(version.Id),
            offering.Name,
            normalizedCurrency,
            entry.UnitPrice,
            version.EffectiveFromUtc,
            rental.MinDurationMinutes,
            rental.MaxDurationMinutes,
            rental.IncrementMinutes,
            offering.TaxCategoryId.HasValue ? _ids.Encrypt(offering.TaxCategoryId.Value) : null
        );
    }

    private Result<ResourceRentalPriceConfigurationDetailResponse> NotFound() =>
        Error.NotFound(ErrorCodes.NotFound, _l["pricing.configurationNotFound"]);
}
