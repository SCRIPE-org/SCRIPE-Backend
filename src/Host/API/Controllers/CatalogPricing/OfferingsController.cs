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

namespace API.Controllers.CatalogPricing;

/// <summary>Sovereign catalog offering endpoints for generic and operationally scoped pricing.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/catalog-pricing/offerings")]
[BelongsToModule("CatalogPricing")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class OfferingsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("catalog-pricing.view-commercials.view")]
    [ProducesResponseType(typeof(PagedResult<OfferingListResponse>), StatusCodes.Status200OK)]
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
            new GetOfferingsQuery(status, branchId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{offeringId}")]
    [PermissionRequired("catalog-pricing.view-commercials.view")]
    [ProducesResponseType(typeof(OfferingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string offeringId, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetOfferingByIdQuery(offeringId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("catalog-pricing.publish-offering.manage")]
    [ProducesResponseType(typeof(OfferingResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOfferingRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new CreateOfferingCommand(
                request.CatalogItemId,
                request.Name,
                request.Description,
                request.DefaultCurrencyCode,
                request.PricingUnit,
                request.BranchId,
                request.SiteId,
                request.DepartmentId,
                request.TaxCategoryId,
                request.InitialUnitPrice
            ),
            ct
        );
        return result.IsSuccess
            ? Created($"/api/v1/catalog-pricing/offerings/{result.Value.Id}", result.Value)
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{offeringId}/publish")]
    [PermissionRequired("catalog-pricing.publish-offering.manage")]
    [ProducesResponseType(typeof(OfferingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(string offeringId, CancellationToken ct = default)
    {
        var result = await mediator.Send(new PublishOfferingCommand(offeringId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
