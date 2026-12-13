using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Application.Queries;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CatalogPricing;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog-pricing/tax-categories")]
[Authorize]
[BelongsToModule("CatalogPricing")]
[EnableRateLimiting("per-user")]
public sealed class TaxCategoriesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("catalog-pricing.view-commercials.view")]
    [ProducesResponseType(typeof(IReadOnlyList<TaxCategoryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetTaxCategoriesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("catalog-pricing.apply-discount-tax.manage")]
    [ProducesResponseType(typeof(TaxCategoryResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTaxCategoryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new CreateTaxCategoryCommand(
                request.Name,
                request.Code,
                request.RatePercentage,
                request.IsInclusive
            ),
            ct
        );
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ErrorResult(result.Error);
    }
}
