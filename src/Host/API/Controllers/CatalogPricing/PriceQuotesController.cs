using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Application.Queries;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>Server-authoritative commercial price quotes for Venue rentals and generic offerings.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog-pricing/price-quotes")]
[BelongsToModule("CatalogPricing")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class PriceQuotesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("catalog-pricing.calculate-quote.view")]
    [ProducesResponseType(typeof(PagedResult<PriceQuoteResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status = null,
        [FromQuery] string? branchId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await mediator.Send(
            new GetPriceQuotesQuery(status, branchId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{priceQuoteId}")]
    [PermissionRequired("catalog-pricing.calculate-quote.view")]
    [ProducesResponseType(typeof(PriceQuoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string priceQuoteId, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetPriceQuoteByIdQuery(priceQuoteId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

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
                request.ContactId,
                request.Quantity,
                request.RequestedStartUtc,
                request.RequestedEndUtc,
                request.CurrencyCode,
                request.ExpiresAtUtc,
                BranchId: request.BranchId,
                SiteId: request.SiteId,
                DepartmentId: request.DepartmentId,
                SourceEntityTypeKey: request.SourceEntityTypeKey,
                SourceEntityId: request.SourceEntityId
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
