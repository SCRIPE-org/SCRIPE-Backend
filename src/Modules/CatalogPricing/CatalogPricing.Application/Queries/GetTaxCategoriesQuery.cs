using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CatalogPricing.Application.Queries;

public sealed record GetTaxCategoriesQuery : IQuery<Result<IReadOnlyList<TaxCategoryResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
