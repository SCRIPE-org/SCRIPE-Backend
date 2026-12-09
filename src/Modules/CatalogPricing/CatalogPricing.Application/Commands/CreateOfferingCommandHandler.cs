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
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Creates a standalone or branch-scoped <see cref="Offering"/> with optional initial catalog item
/// and standard price book entry. Enforces fail-closed OrganizationCore operational scope.
/// </summary>
public sealed class CreateOfferingCommandHandler
    : IRequestHandler<CreateOfferingCommand, Result<OfferingResponse>>
{
    private const string Permission = "catalog-pricing.publish-offering.manage";
    private readonly ICatalogItemRepository _catalogItems;
    private readonly IOfferingRepository _offerings;
    private readonly IPriceBookRepository _priceBooks;
    private readonly IPriceBookVersionRepository _versions;
    private readonly IPriceEntryRepository _entries;
    private readonly ITaxCategoryRepository _taxes;
    private readonly CatalogPricingOperationalScopeGuard _scope;
    private readonly ICatalogPricingUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _l;
    private readonly ILogger<CreateOfferingCommandHandler> _logger;
    private readonly IBranchReader? _branches;
    private readonly ISiteReader? _sites;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
    public CreateOfferingCommandHandler(
        ICatalogItemRepository catalogItems,
        IOfferingRepository offerings,
        IPriceBookRepository priceBooks,
        IPriceBookVersionRepository versions,
        IPriceEntryRepository entries,
        ITaxCategoryRepository taxes,
        CatalogPricingOperationalScopeGuard scope,
        ICatalogPricingUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ILogger<CreateOfferingCommandHandler> logger,
        IBranchReader? branches = null,
        ISiteReader? sites = null,
        IDepartmentReader? departments = null
    )
    {
        _catalogItems = catalogItems;
        _offerings = offerings;
        _priceBooks = priceBooks;
        _versions = versions;
        _entries = entries;
        _taxes = taxes;
        _scope = scope;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _clock = clock;
        _l = localizer;
        _logger = logger;
        _branches = branches;
        _sites = sites;
        _departments = departments;
    }

    public async Task<Result<OfferingResponse>> Handle(
        CreateOfferingCommand request,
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

        var name = request.Name?.Trim();
        var currency = request.DefaultCurrencyCode?.Trim().ToUpperInvariant();
        if (
            string.IsNullOrWhiteSpace(name)
            || name.Length > 200
            || currency is null
            || currency.Length != 3
            || !currency.All(char.IsLetter)
            || !Enum.TryParse<PricingUnit>(
                request.PricingUnit?.Trim(),
                ignoreCase: true,
                out var unit
            )
            || (request.InitialUnitPrice.HasValue && request.InitialUnitPrice.Value < 0m)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.configurationInputInvalid"]
            );
        }

        var catalogItemId = DecryptOptional(request.CatalogItemId, out var badCatalogId);
        var branchId = DecryptOptional(request.BranchId, out var badBranchId);
        var siteId = DecryptOptional(request.SiteId, out var badSiteId);
        var deptId = DecryptOptional(request.DepartmentId, out var badDeptId);
        var taxId = DecryptOptional(request.TaxCategoryId, out var badTaxId);
        if (badCatalogId || badBranchId || badSiteId || badDeptId || badTaxId)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["pricing.configurationInputInvalid"]
            );

        if (
            branchId.HasValue
            && (
                _branches is null
                || !(await _branches.GetByIdAsync(tenantId.Value, branchId.Value, ct)).IsSuccess
            )
        )
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        if (
            siteId.HasValue
            && (
                _sites is null
                || !(await _sites.GetByIdAsync(tenantId.Value, siteId.Value, ct)).IsSuccess
            )
        )
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        if (deptId.HasValue)
        {
            if (_departments is null)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            var dept = await _departments.GetByIdAsync(tenantId.Value, deptId.Value, ct);
            if (!dept.IsSuccess || (branchId.HasValue && dept.Value.BranchId != branchId.Value))
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            branchId ??= dept.Value.BranchId;
        }

        var scopeCheck = await _scope.EnsureCanAccessScopeAsync(
            tenantId.Value,
            branchId,
            siteId,
            deptId,
            ct: ct
        );
        if (!scopeCheck.IsSuccess)
            return scopeCheck.Error;

        if (taxId.HasValue)
        {
            var tax = await _taxes.GetByIdAsync(taxId.Value, ct);
            if (
                tax is null
                || tax.IsDeleted
                || tax.TenantId != tenantId.Value
                || tax.Status != TaxCategoryStatus.Active
            )
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
        }

        Guid resolvedCatalogItemId;
        if (catalogItemId.HasValue)
        {
            var item = await _catalogItems.GetByIdAsync(catalogItemId.Value, ct);
            if (item is null || item.IsDeleted || item.TenantId != tenantId.Value)
                return Error.NotFound(ErrorCodes.NotFound, _l["pricing.offeringNotFound"]);
            resolvedCatalogItemId = item.Id;
        }
        else
        {
            var itemId = Guid.NewGuid();
            await _catalogItems.AddAsync(
                new CatalogItem
                {
                    Id = itemId,
                    TenantId = tenantId.Value,
                    Name = name,
                    Code = $"CAT-{itemId:N}"[..24],
                    Category = "Standard Offering",
                    Status = CatalogItemStatus.Active,
                },
                ct
            );
            resolvedCatalogItemId = itemId;
        }

        var now = _clock.UtcNow;
        var offering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            CatalogItemId = resolvedCatalogItemId,
            Name = name,
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim(),
            Status = OfferingStatus.Draft,
            DefaultCurrencyCode = currency,
            TaxCategoryId = taxId,
            PricingUnit = unit,
            BranchId = branchId,
            SiteId = siteId,
            DepartmentId = deptId,
            CreatedAt = now,
        };
        await _offerings.AddAsync(offering, ct);

        if (request.InitialUnitPrice.HasValue)
        {
            var book = new PriceBook
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                Name = $"{name} price book",
                Code = $"PB-{Guid.NewGuid():N}"[..24],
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
                EffectiveFromUtc = now,
                PublishedAtUtc = now,
            };
            var entry = new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                PriceBookVersionId = version.Id,
                OfferingId = offering.Id,
                Priority = 0,
                UnitPrice = request.InitialUnitPrice.Value,
                CurrencyCode = currency,
            };
            await _priceBooks.AddAsync(book, ct);
            await _versions.AddAsync(version, ct);
            await _entries.AddAsync(entry, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Offering created. TenantId={TenantId} OfferingId={OfferingId} BranchId={BranchId}",
            tenantId.Value,
            offering.Id,
            offering.BranchId
        );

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
            request.InitialUnitPrice,
            request.InitialUnitPrice.HasValue ? currency : null,
            taxId.HasValue ? _ids.Encrypt(taxId.Value) : null,
            branchId.HasValue ? _ids.Encrypt(branchId.Value) : null,
            siteId.HasValue ? _ids.Encrypt(siteId.Value) : null,
            deptId.HasValue ? _ids.Encrypt(deptId.Value) : null
        );
    }

    private Guid? DecryptOptional(string? value, out bool invalid)
    {
        if (value is null)
        {
            invalid = false;
            return null;
        }
        var parsed = _ids.TryDecrypt(value);
        invalid = !parsed.HasValue || parsed.Value == Guid.Empty;
        return parsed;
    }
}
