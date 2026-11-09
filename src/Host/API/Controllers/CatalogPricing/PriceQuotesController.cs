using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>Server-authoritative, provisional Venue price quotes. This endpoint calculates from
/// CatalogPricing facts only; it neither creates a booking nor records payment.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog-pricing/price-quotes")]
[BelongsToModule("CatalogPricing")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class PriceQuotesController(ISender mediator) : ControllerBase
{
    [HttpPost("calculate")]
    [PermissionRequired("catalog-pricing.calculate-quote.view")]
    [ProducesResponseType(typeof(PriceQuoteResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Calculate(
        [FromBody] CalculatePriceQuoteRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new CalculatePriceQuoteCommand(
                request.OfferingId,
                request.SchedulableResourceId,
                request.PartyId,
                request.Quantity,
                request.RequestedStartUtc,
                request.RequestedEndUtc,
                request.CurrencyCode,
                request.ExpiresAtUtc
            ),
            ct
        );

        return result.IsSuccess
            ? this.ToIdempotentCreatedResult(
                $"/api/v1/catalog-pricing/price-quotes/{result.Value.Id}",
                result.Value,
                result.Value.WasIdempotentReplay
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{priceQuoteId}/override")]
    [PermissionRequired("catalog-pricing.override-price.manage")]
    [ProducesResponseType(typeof(PriceQuoteOverrideResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Override(
        string priceQuoteId,
        [FromBody] OverridePriceQuoteRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new OverridePriceQuoteCommand(priceQuoteId, request.AdjustmentAmount, request.Reason),
            ct
        );
        return result.IsSuccess
            ? this.ToIdempotentOkResult(result.Value, result.Value.WasIdempotentReplay)
            : this.ErrorResult(result.Error);
    }
}
