using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant-facing Stripe Connect endpoints.
/// Allows a tenant administrator to securely manage their own Stripe Connect onboarding,
/// view their status, and access their Express dashboard.
///
/// SECURITY COMPLIANCE:
/// - OWASP A01: Broken Access Control ' [AdminOnly] ensures only tenant administrators can access.
/// - OWASP A01: Tenant Isolation ' TenantId is securely extracted from JWT context (ICurrentUser).
/// - OWASP A04: Rate limiting applied to prevent abuse.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenant-stripe-connect")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TenantStripeConnectController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public TenantStripeConnectController(
        IMediator mediator,
        ICurrentUser currentUser,
        IIdEncryptionService enc
    )
    {
        _mediator = mediator;
        _currentUser = currentUser;
        _enc = enc;
    }

    /// <summary>Resolve the tenant ID from JWT context, encrypt it for handler consumption.</summary>
    private string GetEncryptedTenantId()
    {
        var tenantId = _currentUser.EffectiveTenantId
            ?? throw new UnauthorizedAccessException("No tenant context available.");
        return _enc.Encrypt(tenantId);
    }

    /// <summary>Get the Stripe Connect account status for the current tenant.</summary>
    [HttpGet("status")]
    [PermissionRequired("tenant_stripe_connect.view")]
    [ProducesResponseType(typeof(ConnectAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatus(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new GetConnectAccountQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a Stripe Connect Express account and return the onboarding URL.</summary>
    [HttpPost("onboard")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(ConnectAccountResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Onboard(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new CreateConnectAccountCommand(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Generate a fresh onboarding link if the previous one expired.</summary>
    [HttpPost("refresh-link")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RefreshLink(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new RefreshOnboardingLinkCommand(tenantId), ct);
        return result.IsSuccess ? Ok(new { url = result.Value }) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Get a login link to the Stripe Express Dashboard.</summary>
    [HttpPost("dashboard")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDashboardLink(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new GetConnectDashboardLinkQuery(tenantId), ct);
        return result.IsSuccess ? Ok(new { url = result.Value }) : NotFound(new { error = result.Error.Message });
    }
}
