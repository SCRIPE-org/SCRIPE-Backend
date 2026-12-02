using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Billing.ConfigureTenantGateway;
using Entitlements.Application.Commands.Billing.RemoveTenantGateway;
using Entitlements.Application.Commands.Billing.VerifyTenantGateway;
using Entitlements.Application.DTOs.Billing;
using Entitlements.Application.Queries.Billing.GetTenantGateways;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Manages tenant-specific payment gateway configurations.
/// Tenant admins can configure their own Stripe, PayPal, or Paymob credentials.
///
/// SECURITY:
/// - [AdminOnly] ensures only admin-level users (tenant admins) can access
/// - Per-endpoint permission checks match seeded permissions
/// - TenantId resolved from JWT — no cross-tenant access possible
/// - Encrypted credentials are NEVER returned in responses
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/tenant-gateways")]
[ApiVersion("1.0")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("tenant_payment_gateways")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TenantPaymentGatewaysController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public TenantPaymentGatewaysController(
        ISender mediator,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Lists all configured payment gateways for the current tenant.
    /// </summary>
    [HttpGet]
    [PermissionRequired("tenant_payment_gateways.view")]
    public async Task<IActionResult> GetCurrentTenantGateways(CancellationToken ct)
    {
        var tenantId =
            _currentUser.TenantId
            ?? throw new UnauthorizedAccessException("User is not associated with a tenant.");
        var result = await _mediator.Send(new GetTenantGatewaysQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Configures or updates a payment gateway for the current tenant.
    /// Credentials are AES-encrypted at rest.
    /// </summary>
    [HttpPost]
    [PermissionRequired("tenant_payment_gateways.configure")]
    public async Task<IActionResult> ConfigureGateway(
        [FromBody] ConfigureTenantGatewayRequest request,
        CancellationToken ct
    )
    {
        var tenantId =
            _currentUser.TenantId
            ?? throw new UnauthorizedAccessException("User is not associated with a tenant.");
        var command = new ConfigureTenantGatewayCommand(
            tenantId,
            request.GatewayType,
            request.ApiKey,
            request.SecretKey,
            request.WebhookSecret,
            request.MerchantId,
            request.DisplayLabel,
            request.IsTestMode
        );

        var result = await _mediator.Send(command, ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(new { id = _idEncryption.Encrypt(result.Value) });
    }

    /// <summary>
    /// Tests connectivity for a configured gateway by making a live API call.
    /// </summary>
    [HttpPost("{gatewayType}/verify")]
    [PermissionRequired("tenant_payment_gateways.verify")]
    public async Task<IActionResult> VerifyGateway(
        PaymentGatewayType gatewayType,
        CancellationToken ct
    )
    {
        var tenantId =
            _currentUser.TenantId
            ?? throw new UnauthorizedAccessException("User is not associated with a tenant.");
        var command = new VerifyTenantGatewayCommand(tenantId, gatewayType);

        var result = await _mediator.Send(command, ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return Ok(new { isVerified = result.Value });
    }

    /// <summary>
    /// Removes a configured gateway and purges its encrypted credentials.
    /// </summary>
    [HttpDelete("{gatewayType}")]
    [PermissionRequired("tenant_payment_gateways.remove")]
    public async Task<IActionResult> RemoveGateway(
        PaymentGatewayType gatewayType,
        CancellationToken ct
    )
    {
        var tenantId =
            _currentUser.TenantId
            ?? throw new UnauthorizedAccessException("User is not associated with a tenant.");
        var command = new RemoveTenantGatewayCommand(tenantId, gatewayType);

        var result = await _mediator.Send(command, ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        return NoContent();
    }
}
