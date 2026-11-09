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
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Represents the ConfigureResourceRentalPriceCommandHandler type.
/// </summary>
public sealed class ConfigureResourceRentalPriceCommandHandler(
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

    public async Task<Result<ResourceRentalPriceConfigurationResponse>> Handle(
        ConfigureResourceRentalPriceCommand request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                localizer["pricing.tenantRequired"]
            );
        if (RequiredPermissions.Any(permission => !currentUser.HasPermission(permission)))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                localizer["pricing.configurationPermissionDenied"]
            );

        var resourceId = ids.TryDecrypt(request.SchedulableResourceId);
        var displayName = request.DisplayName?.Trim();
        var currency = request.CurrencyCode?.Trim().ToUpperInvariant();
        var idempotencyKey = request.IdempotencyKey?.Trim();
        var taxCategoryId = string.IsNullOrWhiteSpace(request.TaxCategoryId)
            ? (Guid?)null
            : ids.TryDecrypt(request.TaxCategoryId);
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
            || request.EffectiveFromUtc < clock.UtcNow.AddMinutes(-5)
            || !ValidDurationBounds(
                request.MinDurationMinutes,
                request.MaxDurationMinutes,
                request.IncrementMinutes
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                localizer["pricing.configurationInputInvalid"]
            );
        }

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
            return Error.NotFound(ErrorCodes.NotFound, localizer["pricing.configurationNotFound"]);
        }

        TaxCategory? tax = null;
        if (taxCategoryId.HasValue)
        {
            tax = await taxes.GetByIdAsync(taxCategoryId.Value, ct);
            if (
                tax is null
                || tax.IsDeleted
                || tax.TenantId != tenantId.Value
                || tax.Status != TaxCategoryStatus.Active
            )
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    localizer["pricing.configurationNotFound"]
                );
            if (!currentUser.HasPermission("catalog-pricing.apply-discount-tax.manage"))
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    localizer["pricing.taxPermissionDenied"]
                );
        }

        var replay = await priceBookVersions.GetByConfigurationIdempotencyKeyAsync(
            idempotencyKey,
            ct
        );
        if (replay is not null)
            return await ReplayAsync(replay, resourceId.Value, request, currency, ct);

        // This is a mutation path. The existing rental must stay tracked so the Version
        // concurrency predicate uses the persisted value rather than the incremented one.
        var existingRentals = await rentals.GetByResourceIdForUpdateAsync(resourceId.Value, ct);
        var currentRentals = existingRentals.Where(item => item.PriceBookId.HasValue).ToArray();
        if (currentRentals.Length > 1)
        {
            logger.LogError(
                "Resource rental price configuration is ambiguous. TenantId={TenantId} ResourceId={ResourceId} Count={Count}",
                tenantId.Value,
                resourceId.Value,
                currentRentals.Length
            );
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.configurationAmbiguous"]
            );
        }

        ResourceRentalOffering rental;
        Offering offering;
        PriceBook? priorBook = null;
        if (currentRentals.Length == 1)
        {
            rental = currentRentals[0];
            var fetchedOffering = await offerings.GetByIdAsync(rental.OfferingId, ct);
            if (fetchedOffering is null)
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    $"Rental offering {rental.Id} has no CatalogPricing offering."
                );
            offering = fetchedOffering;
            if (offering.TenantId != tenantId.Value || offering.Status != OfferingStatus.Published)
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    localizer["pricing.configurationNotFound"]
                );
            if (
                offering.TaxCategoryId != taxCategoryId
                && !currentUser.HasPermission("catalog-pricing.apply-discount-tax.manage")
            )
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    localizer["pricing.taxPermissionDenied"]
                );
            priorBook = await priceBooks.GetByIdAsync(rental.PriceBookId!.Value, ct);
            if (priorBook is null || priorBook.TenantId != tenantId.Value)
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    localizer["pricing.configurationAmbiguous"]
                );
        }
        else if (existingRentals.Count > 0)
        {
            // Legacy unconfigured rentals are deliberately not guessed over; an operator must
            // repair the ambiguity rather than attach a price book to an arbitrary row.
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.configurationAmbiguous"]
            );
        }
        else
        {
            var code = $"CAT-{resourceId.Value:N}";
            if (await catalogItems.CodeExistsAsync(code, ct))
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    localizer["pricing.configurationConcurrent"]
                );

            var catalogItem = new CatalogItem
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                Name = displayName,
                Code = code,
                Category = "Venue resource rental",
                Status = CatalogItemStatus.Active,
            };
            offering = new Offering
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                CatalogItemId = catalogItem.Id,
                Name = displayName,
                Status = OfferingStatus.Published,
                PublishedAtUtc = clock.UtcNow,
                DefaultCurrencyCode = currency,
                PricingUnit = PricingUnit.PerHour,
                TaxCategoryId = taxCategoryId,
            };
            rental = new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OfferingId = offering.Id,
                ResourceId = resourceId.Value,
                MinDurationMinutes = request.MinDurationMinutes,
                MaxDurationMinutes = request.MaxDurationMinutes,
                IncrementMinutes = request.IncrementMinutes,
            };
            await catalogItems.AddAsync(catalogItem, ct);
            await offerings.AddAsync(offering, ct);
            await rentals.AddAsync(rental, ct);
        }

        offering.TaxCategoryId = taxCategoryId;

        var book = new PriceBook
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            Name = $"{offering.Name} standard rate",
            Code = $"PB-{Guid.NewGuid():N}",
            DefaultCurrencyCode = currency,
            Status = PriceBookStatus.Active,
        };
        var version = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PriceBookId = book.Id,
            VersionNumber = 1,
            Status = PriceBookVersionStatus.Published,
            EffectiveFromUtc = request.EffectiveFromUtc,
            PublishedAtUtc = clock.UtcNow,
            ConfigurationIdempotencyKey = idempotencyKey,
        };
        var entry = new PriceEntry
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PriceBookVersionId = version.Id,
            OfferingId = offering.Id,
            Priority = 0,
            UnitPrice = request.UnitPrice,
            CurrencyCode = currency,
        };

        rental.PriceBookId = book.Id;
        if (priorBook is not null)
        {
            priorBook.Status = PriceBookStatus.Archived;
            rental.Version++;
        }
        await priceBooks.AddAsync(book, ct);
        await priceBookVersions.AddAsync(version, ct);
        await priceEntries.AddAsync(entry, ct);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                localizer["pricing.configurationConcurrent"]
            );
        }
        catch (DbUpdateException)
        {
            var concurrentReplay = await priceBookVersions.GetByConfigurationIdempotencyKeyAsync(
                idempotencyKey,
                ct
            );
            if (concurrentReplay is not null)
                return await ReplayAsync(concurrentReplay, resourceId.Value, request, currency, ct);
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.configurationConcurrent"]
            );
        }

        logger.LogInformation(
            "Resource rental price configured. TenantId={TenantId} ResourceId={ResourceId} OfferingId={OfferingId} PriceBookId={PriceBookId} VersionId={VersionId} ActorId={ActorId}",
            tenantId.Value,
            resourceId.Value,
            offering.Id,
            book.Id,
            version.Id,
            currentUser.Id
        );
        return ToResponse(rental, offering, book, version, entry, ids, wasReplay: false);
    }

    private async Task<Result<ResourceRentalPriceConfigurationResponse>> ReplayAsync(
        PriceBookVersion version,
        Guid resourceId,
        ConfigureResourceRentalPriceCommand request,
        string currency,
        CancellationToken ct
    )
    {
        var rentalsForResource = await rentals.GetByResourceIdAsync(resourceId, ct);
        var rental = rentalsForResource.SingleOrDefault(item =>
            item.PriceBookId == version.PriceBookId
        );
        var entry = rental is null
            ? null
            : await priceEntries.GetByVersionAndOfferingAsync(version.Id, rental.OfferingId, ct);
        var offering = rental is null ? null : await offerings.GetByIdAsync(rental.OfferingId, ct);
        var book = await priceBooks.GetByIdAsync(version.PriceBookId, ct);
        if (
            rental is null
            || entry is null
            || offering is null
            || book is null
            || entry.UnitPrice != request.UnitPrice
            || !string.Equals(entry.CurrencyCode, currency, StringComparison.Ordinal)
            || version.EffectiveFromUtc != request.EffectiveFromUtc
            || rental.MinDurationMinutes != request.MinDurationMinutes
            || rental.MaxDurationMinutes != request.MaxDurationMinutes
            || rental.IncrementMinutes != request.IncrementMinutes
            || offering.TaxCategoryId
                != (
                    string.IsNullOrWhiteSpace(request.TaxCategoryId)
                        ? null
                        : ids.TryDecrypt(request.TaxCategoryId)
                )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                localizer["pricing.configurationIdempotencyMismatch"]
            );
        }

        return ToResponse(rental, offering, book, version, entry, ids, wasReplay: true);
    }

    private static bool ValidDurationBounds(int? minimum, int? maximum, int? increment) =>
        (!minimum.HasValue || minimum > 0)
        && (!maximum.HasValue || maximum > 0)
        && (!increment.HasValue || increment > 0)
        && (!minimum.HasValue || !maximum.HasValue || minimum <= maximum);

    private static ResourceRentalPriceConfigurationResponse ToResponse(
        ResourceRentalOffering rental,
        Offering offering,
        PriceBook book,
        PriceBookVersion version,
        PriceEntry entry,
        IIdEncryptionService ids,
        bool wasReplay
    ) =>
        new(
            ids.Encrypt(rental.Id),
            ids.Encrypt(rental.ResourceId),
            ids.Encrypt(offering.Id),
            ids.Encrypt(book.Id),
            ids.Encrypt(version.Id),
            offering.Name,
            entry.CurrencyCode,
            entry.UnitPrice,
            version.EffectiveFromUtc,
            rental.MinDurationMinutes,
            rental.MaxDurationMinutes,
            rental.IncrementMinutes,
            offering.TaxCategoryId.HasValue ? ids.Encrypt(offering.TaxCategoryId.Value) : null,
            wasReplay
        );
}
