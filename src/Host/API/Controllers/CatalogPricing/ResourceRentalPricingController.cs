using AstraFlow.Mediator;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers.CatalogPricing;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog-pricing/resource-rental-prices")]
public sealed class ResourceRentalPricingController(ISender mediator) : ControllerBase
{
    /// <summary>Creates the initial or replacement standard rate for one scoped, published resource.</summary>
    [HttpPost]
    [PermissionRequired("catalog-pricing.create-price-book-version.manage")]
    [ProducesResponseType(typeof(ResourceRentalPriceConfigurationResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Configure([FromBody] ConfigureResourceRentalPriceRequest request, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ConfigureResourceRentalPriceCommand(
            request.SchedulableResourceId, request.DisplayName, request.CurrencyCode, request.UnitPrice,
            request.EffectiveFromUtc, request.MinDurationMinutes, request.MaxDurationMinutes,
            request.IncrementMinutes, request.IdempotencyKey), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
