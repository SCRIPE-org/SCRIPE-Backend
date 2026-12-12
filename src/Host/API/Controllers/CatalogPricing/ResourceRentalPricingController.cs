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
[Route("api/v{version:apiVersion}/catalog-pricing/resource-rental-prices")]
[Authorize]
[BelongsToModule("CatalogPricing")]
[EnableRateLimiting("per-user")]
public sealed class ResourceRentalPricingController(ISender mediator) : ControllerBase
{
    /// <summary>Returns the authoritative configured standard rate for one operationally scoped resource.</summary>
    [HttpGet("{schedulableResourceId}")]
    [PermissionRequired("catalog-pricing.view-commercials.view")]
    [ProducesResponseType(
        typeof(ResourceRentalPriceConfigurationDetailResponse),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        string schedulableResourceId,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetResourceRentalPriceConfigurationQuery(schedulableResourceId),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Creates the initial or replacement standard rate for one scoped, published resource.</summary>
    [HttpPost]
    [PermissionRequired("catalog-pricing.create-price-book-version.manage")]
    [ProducesResponseType(
        typeof(ResourceRentalPriceConfigurationResponse),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> Configure(
        [FromBody] ConfigureResourceRentalPriceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new ConfigureResourceRentalPriceCommand(
                request.SchedulableResourceId,
                request.DisplayName,
                request.CurrencyCode,
                request.UnitPrice,
                request.EffectiveFromUtc,
                request.MinDurationMinutes,
                request.MaxDurationMinutes,
                request.IncrementMinutes,
                request.TaxCategoryId
            ),
            ct
        );
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result.Value, result.Value.WasIdempotentReplay)
            : this.ErrorResult(result.Error);
    }
}
