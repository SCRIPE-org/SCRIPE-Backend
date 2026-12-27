using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Marketplace.Application.Commands;
using Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Marketplace;

/// <summary>
/// Manages financial operations for the Marketplace module.
///
/// Endpoints:
///   GET  /marketplace/financials/purchases               — paginated purchase history (user)
///   POST /marketplace/financials/purchases               — record a new app purchase
///   GET  /marketplace/financials/payouts                 — paginated payout history for a developer
///   POST /marketplace/financials/payouts/{id}/process    — trigger payout transfer (platform user)
///   POST /marketplace/financials/payouts/{id}/retry       — retry a Failed payout transfer (platform user)
///   GET  /marketplace/financials/commission-settings      — current platform commission rate
///   PUT  /marketplace/financials/commission-settings      — update the platform commission rate (platform user)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/financials")]
[Authorize]
[OperationalUserOnly]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppFinancialsController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>
    /// Returns a paginated list of all app purchases, optionally filtered by tenant.
    /// Platform user only — requires "apppurchases.view".
    /// </summary>
    [HttpGet("purchases")]
    [PermissionRequired("apppurchases.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPurchases(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default
    )
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.TryDecrypt(tenantId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
                return this.BadRequestError("Invalid tenant ID.");
        }

        var result = await mediator.Send(
            new GetAppPurchasesQuery(page, Math.Min(pageSize, 100), decryptedTenantId),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Records a new app purchase for a tenant.
    /// Requires "apppurchases.create" permission.
    /// Validates the listing is published and prevents duplicate purchases.
    /// </summary>
    [HttpPost("purchases")]
    [PermissionRequired("apppurchases.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Purchase(
        [FromBody] CreateAppPurchaseRequest request,
        CancellationToken ct
    )
    {
        var decryptedListingId = idEncryption.TryDecrypt(request.AppListingId);
        var decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
        if (
            decryptedListingId is null
            || decryptedListingId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return this.BadRequestError("Invalid app listing or tenant ID.");

        var command = new PurchaseAppCommand(decryptedListingId.Value, decryptedTenantId.Value);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created(
            $"api/v1/marketplace/financials/purchases/{encryptedId}",
            new { id = encryptedId }
        );
    }

    /// <summary>
    /// Returns a paginated list of payouts for a specific developer profile.
    /// Requires "developerpayouts.view" permission.
    /// </summary>
    [HttpGet("payouts")]
    [PermissionRequired("developerpayouts.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPayouts(
        [FromQuery] string developerProfileId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        var decryptedDeveloperProfileId = idEncryption.TryDecrypt(developerProfileId);
        if (decryptedDeveloperProfileId is null || decryptedDeveloperProfileId == Guid.Empty)
            return this.BadRequestError("Invalid developer profile ID.");
        var result = await mediator.Send(
            new GetDeveloperPayoutsQuery(
                decryptedDeveloperProfileId.Value,
                page,
                Math.Min(pageSize, 100)
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Processes a pending payout transfer to a developer.
    /// Transitions: Pending â†’ Processing â†’ Paid.
    /// Requires "developerpayouts.process" permission (platform user only).
    /// </summary>
    [HttpPost("payouts/{id}/process")]
    [PermissionRequired("developerpayouts.process")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ProcessPayout(
        string id,
        [FromBody] ProcessPayoutRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid payout ID.");
        var command = new ProcessPayoutCommand(decryptedId.Value, request.ExternalReference);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>
    /// Retries settlement for a payout that previously failed.
    /// Transitions: Failed â†’ Processing â†’ Paid (or back to Failed on another error).
    /// Requires "developerpayouts.process" permission (platform user only) — the same
    /// permission as the initial process action, since this re-enters the identical
    /// concurrency-safe settlement path, just starting from Failed instead of Pending.
    /// </summary>
    [HttpPost("payouts/{id}/retry")]
    [PermissionRequired("developerpayouts.process")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RetryPayout(
        string id,
        [FromBody] ProcessPayoutRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid payout ID.");
        var command = new RetryFailedPayoutCommand(decryptedId.Value, request.ExternalReference);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>
    /// Returns the current platform-wide marketplace commission settings.
    /// Requires "marketplacesettings.manage" permission (platform user only).
    /// </summary>
    [HttpGet("commission-settings")]
    [PermissionRequired("marketplacesettings.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCommissionSettings(CancellationToken ct)
    {
        var result = await mediator.Send(new GetMarketplaceCommissionSettingsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the platform-wide default marketplace commission rate.
    /// Per-edition and per-developer overrides still take priority over this value.
    /// Requires "marketplacesettings.manage" permission (platform user only).
    /// </summary>
    [HttpPut("commission-settings")]
    [PermissionRequired("marketplacesettings.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateCommissionSettings(
        [FromBody] UpdateMarketplaceCommissionSettingsRequest request,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(
            new UpdateMarketplaceCommissionRateCommand(request.GlobalCommissionRate),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}

/// <summary>Request DTO for updating the platform-wide marketplace commission rate.</summary>
/// <summary>
/// Represents the UpdateMarketplaceCommissionSettingsRequest type.
/// </summary>
public sealed record UpdateMarketplaceCommissionSettingsRequest(decimal GlobalCommissionRate);
