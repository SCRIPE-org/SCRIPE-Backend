using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Editions.CreateEdition;
using Entitlements.Application.Commands.Editions.DeleteEdition;
using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Entitlements.Application.Commands.Editions.UpdateEdition;
using Entitlements.Application.Commands.EditionVersions.CancelEditionVersion;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Editions.GetEditionById;
using Entitlements.Application.Queries.Editions.GetEditionPrices;
using Entitlements.Application.Queries.Editions.GetEditions;
using Entitlements.Application.Queries.EditionVersions.GetEditionVersions;
using Entitlements.Application.Queries.Pricing.PreviewPrice;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Edition management endpoints — manage subscription plans with feature toggles.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("editions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class EditionsController : ControllerBase
{
    private readonly ISender _mediator;

    public EditionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of editions.</summary>
    [HttpGet]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(PagedResult<EditionListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEditions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool includeRetired = false,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetEditionsQuery(page, pageSize, search, includeRetired);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get edition by ID with all feature values.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(EditionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEdition(string id, CancellationToken ct = default)
    {
        var query = new GetEditionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new edition with optional initial feature values.</summary>
    [HttpPost]
    [PermissionRequired("editions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateEdition(
        [FromBody] CreateEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateEditionCommand(
            Name: request.Name,
            DisplayNameEn: request.DisplayNameEn,
            DisplayNameAr: request.DisplayNameAr,
            Description: request.Description,
            Tagline: request.Tagline,
            RecommendationLabels: request.RecommendationLabels,
            FallbackEditionId: request.FallbackEditionId,
            Features: request.Features,
            EditionCategoryId: request.EditionCategoryId,
            AllowMonthly: request.AllowMonthly,
            AllowYearly: request.AllowYearly,
            AllowLifetime: request.AllowLifetime,
            AllowTrial: request.AllowTrial,
            TrialDurationDays: request.TrialDurationDays,
            TrialIsFree: request.TrialIsFree,
            TrialDiscountPercent: request.TrialDiscountPercent,
            GracePeriodDays: request.GracePeriodDays,
            MaxActiveSubscriptions: request.MaxActiveSubscriptions,
            TierLevel: request.TierLevel,
            IsSelfServiceEnabled: request.IsSelfServiceEnabled,
            IsContactSalesOnly: request.IsContactSalesOnly
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/editions/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an edition's metadata.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateEdition(
        string id,
        [FromBody] UpdateEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateEditionCommand(
            Id: id,
            Name: request.Name,
            DisplayNameEn: request.DisplayNameEn,
            DisplayNameAr: request.DisplayNameAr,
            Description: request.Description,
            Tagline: request.Tagline,
            RecommendationLabels: request.RecommendationLabels,
            FallbackEditionId: request.FallbackEditionId,
            OverflowPolicy: request.OverflowPolicy,
            EditionCategoryId: request.EditionCategoryId,
            AllowMonthly: request.AllowMonthly,
            AllowYearly: request.AllowYearly,
            AllowLifetime: request.AllowLifetime,
            AllowTrial: request.AllowTrial,
            TrialDurationDays: request.TrialDurationDays,
            TrialIsFree: request.TrialIsFree,
            TrialDiscountPercent: request.TrialDiscountPercent,
            GracePeriodDays: request.GracePeriodDays,
            MaxActiveSubscriptions: request.MaxActiveSubscriptions,
            TierLevel: request.TierLevel,
            IsSelfServiceEnabled: request.IsSelfServiceEnabled,
            IsContactSalesOnly: request.IsContactSalesOnly
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>Set a feature value on an edition.</summary>
    [HttpPut("{editionId}/features/{featureId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetEditionFeature(
        string editionId,
        string featureId,
        [FromBody] SetEditionFeatureValueRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SetEditionFeatureCommand(
            editionId,
            featureId,
            request.Value,
            request.DisplayLabelEn,
            request.DisplayLabelAr,
            request.IsHighlight,
            request.HighlightOrder
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Delete an edition (soft delete).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("editions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteEdition(string id, CancellationToken ct = default)
    {
        var command = new DeleteEditionCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â”€â”€ Edition Versioning Endpoints â”€â”€

    /// <summary>Get all versions for an edition.</summary>
    [HttpGet("{editionId}/versions")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(List<EditionVersionListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersions(string editionId, CancellationToken ct = default)
    {
        var query = new GetEditionVersionsQuery(editionId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new draft version (snapshots current features).</summary>
    [HttpPost("{editionId}/versions")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateVersion(
        string editionId,
        [FromBody] CreateEditionVersionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateEditionVersionCommand(
            editionId,
            request.ChangeNotes,
            request.FeatureValues,
            request.PricingSnapshot
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/editions/{editionId}/versions/{result.Value}",
                new { id = result.Value }
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>Publish a draft version with a rollout strategy.</summary>
    [HttpPost("{editionId}/versions/{versionId}/publish")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PublishVersion(
        string editionId,
        string versionId,
        [FromBody] PublishEditionVersionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new PublishEditionVersionCommand(
            editionId,
            versionId,
            request.RolloutStrategy,
            request.ScheduledAt,
            request.CanaryPercentage
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Cancel a pending/rolling version.</summary>
    [HttpPost("{editionId}/versions/{versionId}/cancel")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CancelVersion(
        string editionId,
        string versionId,
        CancellationToken ct = default
    )
    {
        var command = new CancelEditionVersionCommand(editionId, versionId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Direct-apply feature changes without versioning.</summary>
    [HttpPost("{editionId}/features/apply")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DirectApplyFeatures(
        string editionId,
        [FromBody] DirectApplyFeaturesRequest request,
        CancellationToken ct = default
    )
    {
        // Map JSON display label overrides â†’ value tuple dict
        Dictionary<string, (string? En, string? Ar)>? labelOverrides = null;
        if (request.DisplayLabelOverrides != null && request.DisplayLabelOverrides.Count > 0)
        {
            labelOverrides = request.DisplayLabelOverrides.ToDictionary(
                kvp => kvp.Key,
                kvp => (kvp.Value.En, kvp.Value.Ar)
            );
        }

        Dictionary<string, (bool IsHighlight, int HighlightOrder)>? highlightOverrides = null;
        if (request.HighlightOverrides != null && request.HighlightOverrides.Count > 0)
        {
            highlightOverrides = request.HighlightOverrides.ToDictionary(
                kvp => kvp.Key,
                kvp => (kvp.Value.IsHighlight, kvp.Value.HighlightOrder)
            );
        }

        var command = new DirectApplyEditionFeaturesCommand(
            editionId,
            request.FeatureValues,
            labelOverrides,
            highlightOverrides
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Remove a feature from an edition.</summary>
    [HttpDelete("{editionId}/features/{featureId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveEditionFeature(
        string editionId,
        string featureId,
        CancellationToken ct = default
    )
    {
        var command = new RemoveEditionFeatureCommand(editionId, featureId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â”€â”€ Edition Pricing Endpoints â”€â”€

    /// <summary>Get all prices for an edition (all currencies and billing cycles).</summary>
    [HttpGet("{editionId}/prices")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(
        typeof(Entitlements.Application.DTOs.EditionPriceListResponse),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEditionPrices(
        string editionId,
        CancellationToken ct = default
    )
    {
        var query = new GetEditionPricesQuery(editionId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Batch set prices for an edition (replaces all existing).</summary>
    [HttpPut("{editionId}/prices")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetEditionPrices(
        string editionId,
        [FromBody] Entitlements.Application.DTOs.SetEditionPricesRequest request,
        CancellationToken ct = default
    )
    {
        var priceEntries = new List<EditionPriceEntry>();
        foreach (var p in request.Prices)
        {
            priceEntries.Add(new EditionPriceEntry(p.Currency, p.BillingCycle, p.Amount));
        }

        var command = new SetEditionPricesCommand(editionId, priceEntries);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Preview price for an edition in a specific currency.</summary>
    [HttpGet("{editionId}/prices/preview")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewPrice(
        string editionId,
        [FromQuery] Core.Domain.Enums.Currency currency = Core.Domain.Enums.Currency.USD,
        [FromQuery]
            Entitlements.Domain.Entities.SubscriptionType type =
            Entitlements.Domain.Entities.SubscriptionType.Monthly,
        CancellationToken ct = default
    )
    {
        var query = new PreviewPriceQuery(editionId, currency, type);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(
                new
                {
                    amount = result.Value,
                    currency = currency.ToString(),
                    billingCycle = type.ToString(),
                }
            )
            : this.ErrorResult(result.Error);
    }
}

/// <summary>Request body for setting a feature value with optional display label overrides and highlight config.</summary>
/// <summary>
/// Represents the SetEditionFeatureValueRequest type.
/// </summary>
public sealed record SetEditionFeatureValueRequest(
    string Value,
    string? DisplayLabelEn = null,
    string? DisplayLabelAr = null,
    bool? IsHighlight = null,
    int? HighlightOrder = null
);

/// <summary>Request body for creating a version.</summary>
/// <summary>
/// Represents the CreateEditionVersionRequest type.
/// </summary>
public sealed record CreateEditionVersionRequest(
    string? ChangeNotes,
    Dictionary<string, string>? FeatureValues = null,
    List<PricingSnapshotItem>? PricingSnapshot = null
);

/// <summary>Request body for publishing a version.</summary>
/// <summary>
/// Represents the PublishEditionVersionRequest type.
/// </summary>
public sealed record PublishEditionVersionRequest(
    string RolloutStrategy,
    DateTime? ScheduledAt,
    int? CanaryPercentage
);

/// <summary>Request body for direct-apply features.</summary>
/// <summary>
/// Represents the DirectApplyFeaturesRequest type.
/// </summary>
public sealed record DirectApplyFeaturesRequest(
    Dictionary<string, string> FeatureValues,
    Dictionary<string, DisplayLabelOverrideItem>? DisplayLabelOverrides = null,
    Dictionary<string, HighlightOverrideItem>? HighlightOverrides = null
);

/// <summary>Display label override for a single feature (used in DirectApply request).</summary>
/// <summary>
/// Represents the DisplayLabelOverrideItem type.
/// </summary>
public sealed record DisplayLabelOverrideItem(string? En = null, string? Ar = null);

/// <summary>Highlight override for a single feature (used in DirectApply request).</summary>
/// <summary>
/// Represents the HighlightOverrideItem type.
/// </summary>
public sealed record HighlightOverrideItem(bool IsHighlight, int HighlightOrder = 0);
