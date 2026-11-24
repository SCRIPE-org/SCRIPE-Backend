using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;
using Entitlements.Application.Queries.Commissions.GetCurrentTenantTransactions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccount;
using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;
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
[API.Filters.Resource("tenant_stripe_connect")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TenantStripeConnectController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public TenantStripeConnectController(
        ISender mediator,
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
        var tenantId =
            _currentUser.EffectiveTenantId
            ?? throw new UnauthorizedAccessException("No tenant context available.");
        return _enc.Encrypt(tenantId);
    }

    /// <summary>Get the Stripe Connect account status for the current tenant.</summary>
    [HttpGet("status")]
    [PermissionRequired("tenant_stripe_connect.view")]
    [ProducesResponseType(typeof(ConnectAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatus(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new GetConnectAccountQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a Stripe Connect Express account and return the onboarding URL.</summary>
    [HttpPost("onboard")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(ConnectAccountResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Onboard(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new CreateConnectAccountCommand(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Generate a fresh onboarding link if the previous one expired.</summary>
    [HttpPost("refresh-link")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RefreshLink(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new RefreshOnboardingLinkCommand(tenantId), ct);
        return result.IsSuccess
            ? Ok(new { onboardingUrl = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get a login link to the Stripe Express Dashboard.</summary>
    [HttpPost("dashboard")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetDashboardLink(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new GetConnectDashboardLinkQuery(tenantId), ct);
        return result.IsSuccess
            ? Ok(new { dashboardUrl = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get the current tenant's transaction history with financial summary.
    /// Returns paginated commission records (payments received, refunds)
    /// plus aggregate KPIs (gross revenue, platform fees, net revenue, total refunded).
    /// </summary>
    [HttpGet("transactions")]
    [PermissionRequired("tenant_stripe_connect.view")]
    [ProducesResponseType(typeof(TenantTransactionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentTenantTransactions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? type = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        // ASVS V13.1.3: Pagination guards
        page = Math.Max(page, 1);
        pageSize = Math.Min(pageSize, 100);

        // OWASP A04: Date range guard — max 1 year
        if (fromDate.HasValue && toDate.HasValue && (toDate.Value - fromDate.Value).TotalDays > 366)
            return this.BadRequestError("Date range must not exceed 1 year.");

        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(
            new GetCurrentTenantTransactionsQuery(
                tenantId,
                page,
                pageSize,
                status,
                type,
                fromDate,
                toDate
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Manually sync the current tenant's Stripe Connect account data from Stripe API.
    /// Updates capabilities, currency, country, and onboarding status.
    /// Returns the refreshed account status for immediate UI update.
    /// </summary>
    [HttpPost("sync")]
    [PermissionRequired("tenant_stripe_connect.manage")]
    [ProducesResponseType(typeof(ConnectAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SyncFromStripe(CancellationToken ct = default)
    {
        var tenantId = GetEncryptedTenantId();
        var result = await _mediator.Send(new SyncCurrentTenantConnectAccountCommand(tenantId), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }
}
