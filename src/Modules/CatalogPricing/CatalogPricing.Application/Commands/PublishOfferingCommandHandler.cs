using AstraFlow.Mediator;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Publishes a draft <see cref="Offering"/> after enforcing permission and operational scope.
/// </summary>
public sealed class PublishOfferingCommandHandler
    : IRequestHandler<PublishOfferingCommand, Result<OfferingResponse>>
{
    private const string Permission = "catalog-pricing.publish-offering.manage";
    private readonly IOfferingRepository _offerings;
    private readonly IResourceRentalOfferingRepository _rentals;
    private readonly IPriceEntryRepository _entries;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceReader? _resources;

    [ActivatorUtilitiesConstructor]
    public PublishOfferingCommandHandler(
        IOfferingRepository offerings,
        IResourceRentalOfferingRepository rentals,
        IPriceEntryRepository entries,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ISchedulableResourceReader? resources = null
    )
    {
        _offerings = offerings;
        _rentals = rentals;
        _entries = entries;
        _scope = scope;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _clock = clock;
        _l = localizer;
        _resources = resources;
    }

    public async Task<Result<OfferingResponse>> Handle(
        PublishOfferingCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["pricing.tenantRequired"]);
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["pricing.configurationPermissionDenied"]
            );

        var offeringId = _ids.TryDecrypt(request.OfferingId);
        if (!offeringId.HasValue || offeringId.Value == Guid.Empty)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

        var offering = await _offerings.GetByIdAsync(offeringId.Value, ct);
        if (offering is null || offering.IsDeleted || offering.TenantId != tenantId.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);

        var rental = await _rentals.GetByOfferingIdAsync(offering.Id, ct);
        Guid? profileId = null;
        if (rental is not null && !rental.IsDeleted && _resources is not null)
        {
            var res = await _resources.GetByIdAsync(tenantId.Value, rental.ResourceId, ct);
            if (res.IsSuccess)
                profileId = res.Value.FacilityResourceProfileId;
        }

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenantId.Value,
            offering.BranchId,
            offering.SiteId,
            offering.DepartmentId,
            profileId,
            rental?.ResourceId,
            ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (offering.Status == OfferingStatus.Retired)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["pricing.offeringNotPublishable"]
            );

        if (offering.Status == OfferingStatus.Draft)
        {
            offering.Status = OfferingStatus.Published;
            offering.PublishedAtUtc = _clock.UtcNow;
            _offerings.Update(offering);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        var topEntry = (await _entries.GetEffectiveByOfferingAsync(offering.Id, _clock.UtcNow, ct))
            .OrderByDescending(e => e.Priority)
            .FirstOrDefault();

        return new OfferingResponse(
            _ids.Encrypt(offering.Id),
            _ids.Encrypt(offering.CatalogItemId),
            offering.Name,
            offering.Description,
            offering.Status.ToString(),
            offering.DefaultCurrencyCode,
            offering.PricingUnit.ToString(),
            offering.PublishedAtUtc,
            offering.RetiredAtUtc,
            offering.CreatedAt,
            offering.ModifiedAt,
            topEntry?.UnitPrice,
            topEntry?.CurrencyCode,
            offering.TaxCategoryId.HasValue ? _ids.Encrypt(offering.TaxCategoryId.Value) : null,
            offering.BranchId.HasValue ? _ids.Encrypt(offering.BranchId.Value) : null,
            offering.SiteId.HasValue ? _ids.Encrypt(offering.SiteId.Value) : null,
            offering.DepartmentId.HasValue ? _ids.Encrypt(offering.DepartmentId.Value) : null,
            rental is not null ? _ids.Encrypt(rental.ResourceId) : null
        );
    }
}
