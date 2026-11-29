using AstraFlow.Mediator;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Queries;

/// <summary>
/// Represents the GetTaxCategoriesQueryHandler type.
/// </summary>
public sealed class GetTaxCategoriesQueryHandler(
    ITaxCategoryRepository taxes,
    ICurrentUser currentUser,
    IIdEncryptionService ids,
    ILocalizer localizer
) : IRequestHandler<GetTaxCategoriesQuery, Result<IReadOnlyList<TaxCategoryResponse>>>
{
    private const string Permission = "catalog-pricing.view-commercials.view";

    public async Task<Result<IReadOnlyList<TaxCategoryResponse>>> Handle(
        GetTaxCategoriesQuery request,
        CancellationToken ct
    )
    {
        if (!currentUser.EffectiveTenantId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                localizer["pricing.tenantRequired"]
            );
        if (!currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                localizer["pricing.commercialViewPermissionDenied"]
            );

        var categories = await taxes.FindAsync(tax => tax.Status == TaxCategoryStatus.Active, ct);
        return categories
            .OrderBy(tax => tax.Name, StringComparer.OrdinalIgnoreCase)
            .Select(tax => CreateTaxCategoryCommandHandler.ToResponse(tax, ids))
            .ToArray();
    }
}
