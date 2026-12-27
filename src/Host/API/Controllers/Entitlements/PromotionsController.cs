using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Entitlements.Application.Commands.Promotions.ValidatePromoCode;
using Entitlements.Application.Queries.Promotions.GetEditionPromotions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Promotions management — Stripe-style Coupon + Promo Code pattern.
/// Endpoints nested under editions: /api/v1/editions/{editionId}/promotions
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v1/editions/{editionId}/promotions")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("editions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class PromotionsController : ControllerBase
{
    private readonly ISender _mediator;

    public PromotionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get all promotions for an edition.</summary>
    [HttpGet]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(List<EditionPromotionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPromotions(string editionId, CancellationToken ct = default)
    {
        var query = new GetEditionPromotionsQuery(editionId);
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new promotion.</summary>
    [HttpPost]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreatePromotion(
        string editionId,
        [FromBody] CreatePromotionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateEditionPromotionCommand(
            EditionId: editionId,
            Name: request.Name,
            Description: request.Description,
            Type: request.Type,
            DiscountValue: request.DiscountValue,
            DiscountCurrency: request.DiscountCurrency,
            DurationType: request.DurationType,
            DurationMonths: request.DurationMonths,
            DurationDays: request.DurationDays,
            ApplicableCycle: request.ApplicableCycle,
            PromoCode: request.PromoCode,
            RequiresCode: request.RequiresCode,
            ValidFrom: request.ValidFrom,
            ValidUntil: request.ValidUntil,
            MaxRedemptions: request.MaxRedemptions,
            FirstTimeOnly: request.FirstTimeOnly
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/editions/{editionId}/promotions/{result.Value}",
                new { id = result.Value }
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update a promotion (partial).</summary>
    [HttpPut("{promotionId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePromotion(
        string editionId,
        string promotionId,
        [FromBody] UpdatePromotionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateEditionPromotionCommand(
            PromotionId: promotionId,
            Name: request.Name,
            Description: request.Description,
            IsActive: request.IsActive,
            ValidUntil: request.ValidUntil,
            MaxRedemptions: request.MaxRedemptions
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok() : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a promotion.</summary>
    [HttpDelete("{promotionId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePromotion(
        string editionId,
        string promotionId,
        CancellationToken ct = default
    )
    {
        var command = new DeleteEditionPromotionCommand(promotionId);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Validate a promo code (before applying to subscription).</summary>
    [HttpPost("validate-code")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(PromoCodeValidationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ValidatePromoCode(
        string editionId,
        [FromBody] ValidatePromoCodeRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ValidatePromoCodeCommand(editionId, request.PromoCode);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

// â”€â”€ Request DTOs â”€â”€

/// <summary>
/// Represents the CreatePromotionRequest type.
/// </summary>
public sealed record CreatePromotionRequest(
    string Name,
    string? Description,
    string Type,
    decimal DiscountValue,
    string? DiscountCurrency,
    // How long the discount lasts: "Once" | "Forever" | "Months". Defaults to "Once".
    string? DurationType,
    // Required when DurationType="Months". Number of repeating months.
    int? DurationMonths,
    int DurationDays, // Legacy
    string? ApplicableCycle,
    string? PromoCode,
    bool RequiresCode,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int? MaxRedemptions,
    bool FirstTimeOnly
);

/// <summary>
/// Represents the UpdatePromotionRequest type.
/// </summary>
public sealed record UpdatePromotionRequest(
    string? Name,
    string? Description,
    bool? IsActive,
    DateTime? ValidUntil,
    int? MaxRedemptions
);

/// <summary>
/// Represents the ValidatePromoCodeRequest type.
/// </summary>
public sealed record ValidatePromoCodeRequest(string PromoCode);
