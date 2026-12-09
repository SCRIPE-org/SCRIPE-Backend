using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CatalogPricing.Application.Queries;

/// <summary>Returns a paged, operationally-scoped list of offerings.</summary>
public sealed record GetOfferingsQuery(
    string? Status = null,
    string? BranchId = null,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<PagedResult<OfferingListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}

/// <summary>Returns one offering after verifying operational scope.</summary>
public sealed record GetOfferingByIdQuery(string OfferingId)
    : IQuery<Result<OfferingResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}

/// <summary>Returns a paged, operationally-scoped list of price quotes.</summary>
public sealed record GetPriceQuotesQuery(
    string? Status = null,
    string? BranchId = null,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<PagedResult<PriceQuoteResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}

/// <summary>Returns one price quote and its breakdown lines after verifying operational scope.</summary>
public sealed record GetPriceQuoteByIdQuery(string PriceQuoteId)
    : IQuery<Result<PriceQuoteResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
