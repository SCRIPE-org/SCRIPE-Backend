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
/// Lists offerings within the caller's authorized operational scope using SQL-pushed filtering.
/// </summary>
public sealed class GetOfferingsQueryHandler
    : IRequestHandler<GetOfferingsQuery, Result<PagedResult<OfferingListResponse>>>
{
    private const string Permission = "catalog-pricing.view-commercials.view";
    private readonly IOfferingRepository _offerings;
    private readonly IResourceRentalOfferingRepository _rentals;
    private readonly IPriceEntryRepository _entries;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceReader? _resources;

    [ActivatorUtilitiesConstructor]
    public GetOfferingsQueryHandler(
        IOfferingRepository offerings,
        IResourceRentalOfferingRepository rentals,
        IPriceEntryRepository entries,
        CatalogPricingOperationalScopeGuard scope,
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
        _currentUser = currentUser;
        _ids = ids;
        _clock = clock;
        _l = localizer;
        _resources = resources;
    }

    public async Task<Result<PagedResult<OfferingListResponse>>> Handle(
        GetOfferingsQuery request,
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

        OfferingStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (
                !Enum.TryParse<OfferingStatus>(
                    request.Status.Trim(),
                    ignoreCase: true,
                    out var parsedStatus
                )
            )
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["pricing.configurationInputInvalid"]
                );
            statusFilter = parsedStatus;
        }

        Guid? branchFilterId = null;
        if (request.BranchId is not null)
        {
            branchFilterId = _ids.TryDecrypt(request.BranchId);
            if (!branchFilterId.HasValue || branchFilterId.Value == Guid.Empty)
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["pricing.configurationInputInvalid"]
                );

            var branchAccess = await _scope.EnsureCanAccessScopeAsync(
                tenantId.Value,
                branchFilterId,
                null,
                null,
                ct: ct
            );
            if (!branchAccess.IsSuccess)
                return branchAccess.Error;
        }

        var candidates = await _offerings.GetScopeCandidatesAsync(statusFilter, branchFilterId, ct);
        var scopeFilter = await _scope.ResolveAccessibleScopeAsync(
            tenantId.Value,
            candidates.Where(c => c.BranchId.HasValue).Select(c => c.BranchId!.Value).ToArray(),
            candidates
                .Where(c => c.DepartmentId.HasValue)
                .Select(c => c.DepartmentId!.Value)
                .ToArray(),
            candidates.Where(c => c.SiteId.HasValue).Select(c => c.SiteId!.Value).ToArray(),
            [],
            ct
        );

        var allowedRentalOfferings = new HashSet<Guid>();
        var disallowedRentalOfferings = new HashSet<Guid>();
        if (!scopeFilter.IsTenantWide && candidates.Count > 0)
        {
            var rentalRows = await _rentals.GetByOfferingIdsAsync(
                candidates.Select(c => c.Id).ToArray(),
                ct
            );
            foreach (var rental in rentalRows.Where(r => !r.IsDeleted))
            {
                if (_resources is null)
                {
                    disallowedRentalOfferings.Add(rental.OfferingId);
                    continue;
                }

                var res = await _resources.GetByIdAsync(tenantId.Value, rental.ResourceId, ct);
                if (!res.IsSuccess)
                {
                    disallowedRentalOfferings.Add(rental.OfferingId);
                    continue;
                }

                var check = await _scope.EnsureCanAccessAsync(
                    tenantId.Value,
                    res.Value.FacilityResourceProfileId,
                    res.Value.SchedulableResourceId,
                    ct
                );
                if (check.IsSuccess)
                    allowedRentalOfferings.Add(rental.OfferingId);
                else
                    disallowedRentalOfferings.Add(rental.OfferingId);
            }
        }

        var (items, totalCount) = await _offerings.GetScopedPagedAsync(
            statusFilter,
            branchFilterId,
            scopeFilter.IsTenantWide,
            scopeFilter.AllowedBranchIds.ToArray(),
            scopeFilter.AllowedDepartmentIds.ToArray(),
            scopeFilter.AllowedSiteIds.ToArray(),
            allowedRentalOfferings,
            request.Page,
            request.PageSize,
            disallowedRentalOfferings,
            ct
        );

        var itemIds = items.Select(i => i.Id).ToArray();
        var rentalsMap = (await _rentals.GetByOfferingIdsAsync(itemIds, ct))
            .GroupBy(r => r.OfferingId)
            .ToDictionary(g => g.Key, g => g.First().ResourceId);
        var priceMap = (await _entries.GetEffectiveByOfferingIdsAsync(itemIds, _clock.UtcNow, ct))
            .GroupBy(p => p.OfferingId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.Priority).First());

        var mapped = items
            .Select(o =>
            {
                priceMap.TryGetValue(o.Id, out var price);
                rentalsMap.TryGetValue(o.Id, out var resId);
                return new OfferingListResponse(
                    _ids.Encrypt(o.Id),
                    _ids.Encrypt(o.CatalogItemId),
                    o.Name,
                    o.Status.ToString(),
                    o.DefaultCurrencyCode,
                    o.PricingUnit.ToString(),
                    price?.UnitPrice,
                    price?.CurrencyCode,
                    o.BranchId.HasValue ? _ids.Encrypt(o.BranchId.Value) : null,
                    o.SiteId.HasValue ? _ids.Encrypt(o.SiteId.Value) : null,
                    o.DepartmentId.HasValue ? _ids.Encrypt(o.DepartmentId.Value) : null,
                    resId != Guid.Empty ? _ids.Encrypt(resId) : null
                );
            })
            .ToList();

        return new PagedResult<OfferingListResponse>(
            mapped,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
