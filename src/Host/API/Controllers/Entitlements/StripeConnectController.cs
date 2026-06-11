using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;
using Entitlements.Application.Queries.Commissions.GetTenantPayouts;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccount;
using Entitlements.Application.Queries.Connect.GetConnectAccounts;
using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Stripe Connect account lifecycle endpoints.
/// Manages tenant Connect Express account onboarding, commission rates, and dashboard access.
///
/// SECURITY COMPLIANCE:
/// - OWASP A01: Broken Access Control → [AdminOnly] + [PermissionRequired] on every endpoint
/// - OWASP A03: Injection → encrypted tenant IDs, FluentValidation on all commands
/// - OWASP A04: Insecure Design → pagination guards, rate limiting
/// - OWASP A07: Security Misconfiguration → CSRF via middleware, CORS restricted
/// - ASVS V4.1: Authorization checks on every endpoint
/// - ASVS V13.1: API pagination limits enforced
/// - PCI DSS Req 7.1: Least privilege — permission-gated access
/// - PCI DSS Req 8.1: Individual accountability via JWT-based auth
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/stripe-connect")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class StripeConnectController : ControllerBase
{
    private readonly ISender _mediator;

    public StripeConnectController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ── Account Lifecycle ──

    /// <summary>Get the Stripe Connect account status for a tenant.</summary>
    [HttpGet("accounts/{tenantId}")]
    [PermissionRequired("stripe_connect.view")]
    [ProducesResponseType(typeof(ConnectAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAccount(string tenantId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetConnectAccountQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Get all Connect accounts (platform admin view).</summary>
    [HttpGet("accounts")]
    [PermissionRequired("stripe_connect.view")]
    [ProducesResponseType(typeof(PagedResult<ConnectAccountListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAccounts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default
    )
    {
        // ASVS V13.1.3: Pagination guard — prevent resource exhaustion
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var result = await _mediator.Send(
            new GetConnectAccountsQuery(page, pageSize, search, status), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Returns tenants eligible for Stripe Connect onboarding (excludes System/root tenant).
    /// Used to populate the tenant picker in the platform admin UI.
    /// MUST be declared before the {tenantId} catch-all to avoid routing conflicts.
    /// </summary>
    [HttpGet("accounts/eligible-tenants")]
    [PermissionRequired("stripe_connect.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EligibleTenantItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEligibleTenants(
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetEligibleTenantsForConnectQuery(search), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Create a Stripe Connect Express account for a tenant.</summary>
    [HttpPost("accounts")]
    [PermissionRequired("stripe_connect.create")]
    [ProducesResponseType(typeof(ConnectAccountResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAccount(
        [FromBody] CreateConnectRequest request,
        CancellationToken ct = default
    )
    {
        if (request == null || string.IsNullOrWhiteSpace(request.TenantId))
            return BadRequest(new { error = "TenantId is required." });

        var result = await _mediator.Send(new CreateConnectAccountCommand(request.TenantId), ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        // OWASP A01: Don't leak internal IDs in Location header — use encrypted ID
        return Created($"/api/v1/stripe-connect/accounts/{result.Value.AccountId}", result.Value);
    }

    /// <summary>Generate a fresh onboarding link for a tenant whose link has expired.</summary>
    [HttpPost("accounts/{tenantId}/refresh-link")]
    [PermissionRequired("stripe_connect.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefreshOnboardingLink(string tenantId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RefreshOnboardingLinkCommand(tenantId), ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Ok(new { onboardingUrl = result.Value });
    }

    /// <summary>Get the Stripe Express dashboard login link for a tenant.</summary>
    [HttpGet("accounts/{tenantId}/dashboard-link")]
    [PermissionRequired("stripe_connect.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardLink(string tenantId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetConnectDashboardLinkQuery(tenantId), ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Ok(new { dashboardUrl = result.Value });
    }

    // ── Commission Rates ──

    /// <summary>Update per-tenant commission rate override.</summary>
    [HttpPut("accounts/{tenantId}/commission-rate")]
    [PermissionRequired("stripe_connect.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateCommissionRate(
        string tenantId,
        [FromBody] UpdateCommissionRateRequest request,
        CancellationToken ct = default
    )
    {
        if (request == null)
            return BadRequest(new { error = "Request body is required." });

        var result = await _mediator.Send(
            new UpdateTenantCommissionRateCommand(tenantId, request.Rate), ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Get payout history and recent commissions for a specific tenant.
    /// Returns lifetime payout stats (total amount, count, last payout date)
    /// plus the most recent commission records.
    /// </summary>
    [HttpGet("accounts/{tenantId}/payouts")]
    [PermissionRequired("stripe_connect.view")]
    [ProducesResponseType(typeof(PayoutHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantPayouts(
        string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 20);

        var result = await _mediator.Send(
            new GetTenantPayoutsQuery(tenantId, page, pageSize), ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Ok(result.Value);
    }
}

// ── Request DTOs ──
// OWASP A03: Minimal surface — only accept required fields

public record CreateConnectRequest(string TenantId);
public record UpdateCommissionRateRequest(decimal? Rate);
