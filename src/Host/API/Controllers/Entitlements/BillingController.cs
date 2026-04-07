using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Stripe Connect management — onboarding, payment config, and revenue analytics.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/billing")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class BillingController : ControllerBase
{
    private readonly IMediator _mediator;

    public BillingController(IMediator mediator) => _mediator = mediator;

    // ── Payment Configuration ──

    /// <summary>Get tenant payment configuration.</summary>
    [HttpGet("config")]
    [PermissionRequired("billing.view")]
    [ProducesResponseType(typeof(TenantPaymentConfigResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaymentConfig(
        [FromQuery] string tenantId,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTenantPaymentConfigQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update tenant payment mode.</summary>
    [HttpPut("config/mode")]
    [PermissionRequired("billing.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePaymentMode(
        [FromQuery] string tenantId,
        [FromBody] UpdatePaymentModeRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new UpdatePaymentModeCommand(tenantId, request.PaymentMode), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ── Stripe Connect Onboarding ──

    /// <summary>Start Stripe Connect onboarding for a tenant.</summary>
    [HttpPost("connect/onboard")]
    [PermissionRequired("billing.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartOnboarding(
        [FromQuery] string tenantId,
        [FromBody] StartOnboardingRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new StartStripeOnboardingCommand(tenantId, request.Email, request.BusinessName, request.BusinessType, request.Country), ct);
        return result.IsSuccess
            ? Ok(new { onboardingUrl = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    // ── Revenue Analytics ──

    /// <summary>Get platform revenue summary.</summary>
    [HttpGet("revenue")]
    [PermissionRequired("billing.view")]
    [ProducesResponseType(typeof(RevenueSummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRevenueSummary(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetRevenueSummaryQuery(from, to), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ── Module Feature Registry ──

    /// <summary>Get all registered module features.</summary>
    [HttpGet("features")]
    [PermissionRequired("billing.view")]
    [ProducesResponseType(typeof(List<ModuleFeatureDefinitionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetModuleFeatures(
        [FromQuery] string? moduleName = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GetModuleFeatureDefinitionsQuery(moduleName), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ── Public Storefront (no AdminOnly) ──

    /// <summary>Get publicly available plans for end-users.</summary>
    [HttpGet("plans/{tenantId}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<TenantPlanListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPublicPlans(
        string tenantId,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPublicPlansQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }
}
