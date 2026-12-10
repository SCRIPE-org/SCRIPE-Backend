using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Configures initial or replacement standard-rate commercial graphs for a Venue schedulable
/// resource, failing closed if the Venue resource adapter is absent or out of scope.
/// </summary>
public sealed partial class ConfigureResourceRentalPriceCommandHandler
    : IRequestHandler<
        ConfigureResourceRentalPriceCommand,
        Result<ResourceRentalPriceConfigurationResponse>
    >
{
    private static readonly string[] RequiredPermissions =
    [
        "catalog-pricing.create-catalog-item.manage",
        "catalog-pricing.publish-offering.manage",
        "catalog-pricing.create-price-book-version.manage",
    ];

    private readonly ICatalogItemRepository _catalogItems;
    private readonly IOfferingRepository _offerings;
    private readonly IResourceRentalOfferingRepository _rentals;
    private readonly IPriceBookRepository _priceBooks;
    private readonly IPriceBookVersionRepository _priceBookVersions;
    private readonly IPriceEntryRepository _priceEntries;
    private readonly ITaxCategoryRepository _taxes;
    private readonly ISchedulableResourceReader? _resources;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ILogger<ConfigureResourceRentalPriceCommandHandler> _logger;

    [ActivatorUtilitiesConstructor]
    public ConfigureResourceRentalPriceCommandHandler(
        ICatalogItemRepository catalogItems,
        IOfferingRepository offerings,
        IResourceRentalOfferingRepository rentals,
        IPriceBookRepository priceBooks,
        IPriceBookVersionRepository priceBookVersions,
        IPriceEntryRepository priceEntries,
        ITaxCategoryRepository taxes,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<ConfigureResourceRentalPriceCommandHandler> logger,
        ISchedulableResourceReader? resources = null
    )
    {
        _catalogItems = catalogItems;
        _offerings = offerings;
        _rentals = rentals;
        _priceBooks = priceBooks;
        _priceBookVersions = priceBookVersions;
        _priceEntries = priceEntries;
        _taxes = taxes;
        _scope = scope;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _clock = clock;
        _l = localizer;
        _logger = logger;
        _resources = resources;
    }

    /// <summary>Compatibility constructor for existing unit test suites.</summary>
    public ConfigureResourceRentalPriceCommandHandler(
        ICatalogItemRepository catalogItems,
        IOfferingRepository offerings,
        IResourceRentalOfferingRepository rentals,
        IPriceBookRepository priceBooks,
        IPriceBookVersionRepository priceBookVersions,
        IPriceEntryRepository priceEntries,
        ITaxCategoryRepository taxes,
        ISchedulableResourceReader resources,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<ConfigureResourceRentalPriceCommandHandler> logger
    )
        : this(
            catalogItems,
            offerings,
            rentals,
            priceBooks,
            priceBookVersions,
            priceEntries,
            taxes,
            scope,
            unitOfWork,
            currentUser,
            ids,
            clock,
            localizer,
            logger,
            resources
        ) { }

    public async Task<Result<ResourceRentalPriceConfigurationResponse>> Handle(
        ConfigureResourceRentalPriceCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (RequiredPermissions.Any(permission => !_currentUser.HasPermission(permission)))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["pricing.configurationPermissionDenied"]
            );

        var resourceId = _ids.TryDecrypt(request.SchedulableResourceId);
        var displayName = request.DisplayName?.Trim();
        var currency = request.CurrencyCode?.Trim().ToUpperInvariant();
        var idempotencyKey = request.IdempotencyKey?.Trim();
        var taxCategoryId = string.IsNullOrWhiteSpace(request.TaxCategoryId)
            ? (Guid?)null
            : _ids.TryDecrypt(request.TaxCategoryId);
        if (
            !resourceId.HasValue
            || resourceId.Value == Guid.Empty
            || string.IsNullOrWhiteSpace(displayName)
            || displayName.Length > 200
            || request.UnitPrice < 0m
            || currency is null
            || currency.Length != 3
            || !currency.All(char.IsLetter)
            || string.IsNullOrWhiteSpace(idempotencyKey)
            || idempotencyKey.Length > 120
            || (
                !string.IsNullOrWhiteSpace(request.TaxCategoryId)
                && (!taxCategoryId.HasValue || taxCategoryId == Guid.Empty)
            )
            || request.EffectiveFromUtc.Kind != DateTimeKind.Utc
            || request.EffectiveFromUtc < _clock.UtcNow.AddMinutes(-5)
            || !ValidDurationBounds(
                request.MinDurationMinutes,
                request.MaxDurationMinutes,
                request.IncrementMinutes
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.configurationInputInvalid"]
            );
        }

        if (_resources is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.configurationNotFound"]);

        var resource = await _resources.GetByIdAsync(tenantId.Value, resourceId.Value, ct);
        if (
            !resource.IsSuccess
            || !resource.Value.IsPublished
            || !(
                await _scope.EnsureCanAccessAsync(
                    tenantId.Value,
                    resource.Value.FacilityResourceProfileId,
                    resource.Value.SchedulableResourceId,
                    ct
                )
            ).IsSuccess
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.configurationNotFound"]);
        }

        if (taxCategoryId.HasValue)
        {
            var tax = await _taxes.GetByIdAsync(taxCategoryId.Value, ct);
            if (
                tax is null
                || tax.IsDeleted
                || tax.TenantId != tenantId.Value
                || tax.Status != TaxCategoryStatus.Active
            )
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.configurationNotFound"]);
            if (!_currentUser.HasPermission("catalog-pricing.apply-discount-tax.manage"))
                return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.taxPermissionDenied"]);
        }

        var replay = await _priceBookVersions.GetByConfigurationIdempotencyKeyAsync(
            idempotencyKey,
            ct
        );
        if (replay is not null)
            return await ReplayAsync(replay, resourceId.Value, request, currency, ct);

        return await PersistConfigurationAsync(
            tenantId.Value,
            resourceId.Value,
            displayName,
            currency,
            taxCategoryId,
            idempotencyKey,
            request,
            ct
        );
    }
}
