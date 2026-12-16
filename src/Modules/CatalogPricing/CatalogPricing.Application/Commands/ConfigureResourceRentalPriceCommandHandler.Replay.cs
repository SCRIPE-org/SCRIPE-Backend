using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

public sealed partial class ConfigureResourceRentalPriceCommandHandler
{
    private async Task<Result<ResourceRentalPriceConfigurationResponse>> PersistConfigurationAsync(
        Guid tenantId,
        Guid resourceId,
        string displayName,
        string currency,
        Guid? taxCategoryId,
        string idempotencyKey,
        ConfigureResourceRentalPriceCommand request,
        CancellationToken ct
    )
    {
        var existingRentals = await _rentals.GetByResourceIdForUpdateAsync(resourceId, ct);
        var currentRentals = existingRentals.Where(item => item.PriceBookId.HasValue).ToArray();
        if (currentRentals.Length > 1)
        {
            _logger.LogError(
                "Resource rental price configuration is ambiguous. TenantId={TenantId} ResourceId={ResourceId} Count={Count}",
                tenantId,
                resourceId,
                currentRentals.Length
            );
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.configurationAmbiguous"]
            );
        }

        ResourceRentalOffering rental;
        Offering offering;
        PriceBook? priorBook = null;
        if (currentRentals.Length == 1)
        {
            rental = currentRentals[0];
            var fetchedOffering = await _offerings.GetByIdAsync(rental.OfferingId, ct);
            if (fetchedOffering is null)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    $"Rental offering {rental.Id} has no CatalogPricing offering."
                );
            }
            offering = fetchedOffering;
            if (offering.TenantId != tenantId || offering.Status != OfferingStatus.Published)
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["pricing.configurationNotFound"]
                );
            }
            if (
                offering.TaxCategoryId != taxCategoryId
                && !_currentUser.HasPermission("catalog-pricing.apply-discount-tax.manage")
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["pricing.taxPermissionDenied"]);
            }
            priorBook = await _priceBooks.GetByIdAsync(rental.PriceBookId!.Value, ct);
            if (priorBook is null || priorBook.TenantId != tenantId)
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["pricing.configurationAmbiguous"]
                );
            }
        }
        else if (existingRentals.Count > 0)
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.configurationAmbiguous"]
            );
        }
        else
        {
            var code = $"CAT-{resourceId:N}";
            if (await _catalogItems.CodeExistsAsync(code, ct))
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l["pricing.configurationConcurrent"]
                );
            }

            var catalogItem = new CatalogItem
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = displayName,
                Code = code,
                Category = "Venue resource rental",
                Status = CatalogItemStatus.Active,
            };
            offering = new Offering
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CatalogItemId = catalogItem.Id,
                Name = displayName,
                Status = OfferingStatus.Published,
                PublishedAtUtc = _clock.UtcNow,
                DefaultCurrencyCode = currency,
                PricingUnit = PricingUnit.PerHour,
                TaxCategoryId = taxCategoryId,
            };
            rental = new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = offering.Id,
                ResourceId = resourceId,
                MinDurationMinutes = request.MinDurationMinutes,
                MaxDurationMinutes = request.MaxDurationMinutes,
                IncrementMinutes = request.IncrementMinutes,
            };
            await _catalogItems.AddAsync(catalogItem, ct);
            await _offerings.AddAsync(offering, ct);
            await _rentals.AddAsync(rental, ct);
        }

        offering.TaxCategoryId = taxCategoryId;

        var book = new PriceBook
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = $"{offering.Name} standard rate",
            Code = $"PB-{Guid.NewGuid():N}",
            DefaultCurrencyCode = currency,
            Status = PriceBookStatus.Active,
        };
        var version = new PriceBookVersion
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PriceBookId = book.Id,
            VersionNumber = 1,
            Status = PriceBookVersionStatus.Published,
            EffectiveFromUtc = request.EffectiveFromUtc,
            PublishedAtUtc = _clock.UtcNow,
            ConfigurationIdempotencyKey = idempotencyKey,
        };
        var entry = new PriceEntry
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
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
        await _priceBooks.AddAsync(book, ct);
        await _priceBookVersions.AddAsync(version, ct);
        await _priceEntries.AddAsync(entry, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (_unitOfWork.IsConcurrencyConflict(ex))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                _l["pricing.configurationConcurrent"]
            );
        }
        catch (Exception ex) when (_unitOfWork.IsWriteConflict(ex))
        {
            var concurrentReplay = await _priceBookVersions.GetByConfigurationIdempotencyKeyAsync(
                idempotencyKey,
                ct
            );
            if (concurrentReplay is not null)
                return await ReplayAsync(concurrentReplay, resourceId, request, currency, ct);
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.configurationConcurrent"]
            );
        }

        _logger.LogInformation(
            "Resource rental price configured. TenantId={TenantId} ResourceId={ResourceId} OfferingId={OfferingId} PriceBookId={PriceBookId} VersionId={VersionId} ActorId={ActorId}",
            tenantId,
            resourceId,
            offering.Id,
            book.Id,
            version.Id,
            _currentUser.Id
        );
        return ToResponse(rental, offering, book, version, entry, _ids, wasReplay: false);
    }

    private async Task<Result<ResourceRentalPriceConfigurationResponse>> ReplayAsync(
        PriceBookVersion version,
        Guid resourceId,
        ConfigureResourceRentalPriceCommand request,
        string currency,
        CancellationToken ct
    )
    {
        var rentalsForResource = await _rentals.GetByResourceIdAsync(resourceId, ct);
        var rental = rentalsForResource.SingleOrDefault(item =>
            item.PriceBookId == version.PriceBookId
        );
        var entry = rental is null
            ? null
            : await _priceEntries.GetByVersionAndOfferingAsync(version.Id, rental.OfferingId, ct);
        var offering = rental is null ? null : await _offerings.GetByIdAsync(rental.OfferingId, ct);
        var book = await _priceBooks.GetByIdAsync(version.PriceBookId, ct);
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
                        : _ids.TryDecrypt(request.TaxCategoryId)
                )
        )
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.configurationIdempotencyMismatch"]
            );
        }

        return ToResponse(rental, offering, book, version, entry, _ids, wasReplay: true);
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
