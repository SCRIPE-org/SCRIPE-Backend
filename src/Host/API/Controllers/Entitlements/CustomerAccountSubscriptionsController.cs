using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCurrentCustomerAccountSubscription;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptionById;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCustomerAccountSubscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Customer Account Subscription management — assign, cancel, and renew customer account subscriptions to tenant plans (Tier 2).
/// Also exposes the /current endpoint for end-users to check their own subscription.
/// TenantId is resolved from the JWT context (ICurrentUser), not from query params.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/customer-account-subscriptions")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("customer_account_subscriptions")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CustomerAccountSubscriptionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _enc;

    public CustomerAccountSubscriptionsController(
        ISender mediator,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IIdEncryptionService enc
    )
    {
        _mediator = mediator;
        _l = localizer;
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

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // SELF-SERVICE: Subscribe (end-user Stripe Connect checkout flow)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// End-user self-service subscribe: creates a PendingPayment subscription.
    /// The subscription is activated by the Stripe Connect webhook after payment.
    /// Requires a CustomerAccount JWT ([CustomerAccountOnly]) — tenantId is derived from the JWT claim.
    /// </summary>
    [HttpPost("self-subscribe")]
    [CustomerAccountOnly]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SelfSubscribe(
        [FromBody] SelfSubscribeRequest request,
        CancellationToken ct = default
    )
    {
        if (
            _currentUser.EffectiveTenantId is not Guid tenantId
            || _currentUser.Id is not Guid customerAccountId
        )
            return Unauthorized();

        var command = new SelfServiceSubscribeCommand(
            tenantId,
            customerAccountId,
            request.PlanName,
            request.BillingCycle
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created(
            $"/api/v1/customer-account-subscriptions/{result.Value}",
            new { id = result.Value, status = "PendingPayment" }
        );
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // SELF-SERVICE: /current (end-user only)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Get the caller's own active subscription for a given tenant.
    /// End-users call this to check their own plan access.
    /// Returns 204 No Content if the user has no active subscription.
    /// </summary>
    [HttpGet("current")]
    [CustomerAccountOnly]
    [ProducesResponseType(typeof(CustomerAccountSubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentSubscription(CancellationToken ct = default)
    {
        var query = new GetCurrentCustomerAccountSubscriptionQuery(GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return result.Value is null ? NoContent() : Ok(result.Value);
    }

    /// <summary>
    /// End-user self-service cancel of the caller's own subscription. The subscription
    /// id is resolved server-side from the caller's JWT identity (via the same lookup
    /// as GET /current), never accepted from the client, so a user can never cancel another
    /// user's subscription by supplying an arbitrary id.
    /// </summary>
    [HttpPost("current/cancel")]
    [CustomerAccountOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelCurrentSubscription(CancellationToken ct = default)
    {
        var encryptedTenantId = GetEncryptedTenantId();

        var currentResult = await _mediator.Send(
            new GetCurrentCustomerAccountSubscriptionQuery(encryptedTenantId),
            ct
        );
        if (!currentResult.IsSuccess)
            return this.ErrorResult(currentResult.Error);
        if (currentResult.Value is null)
            return this.NotFoundError(_l.NotFound("subscription"));

        var command = new CancelCustomerAccountSubscriptionCommand(
            currentResult.Value.Id,
            encryptedTenantId,
            null
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { message = _l["subscription.cancelSuccess"] });
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: GET LIST
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Get all customer account subscriptions for a tenant (user view, paginated).</summary>
    [HttpGet]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.view")]
    [ProducesResponseType(
        typeof(PagedResult<CustomerAccountSubscriptionListResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? planId = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetCustomerAccountSubscriptionsQuery(
            GetEncryptedTenantId(),
            page,
            pageSize,
            search,
            status,
            planId
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: GET BY ID
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Get a specific customer account subscription by ID.</summary>
    [HttpGet("{id}")]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.view")]
    [ProducesResponseType(typeof(CustomerAccountSubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetCustomerAccountSubscriptionByIdQuery(id, GetEncryptedTenantId());
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: ASSIGN (Create)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Assign a user to a tenant plan (creates a subscription).</summary>
    [HttpPost]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(
        [FromBody] CreateCustomerAccountSubscriptionRequest request,
        CancellationToken ct = default
    )
    {
        var encTenantId = GetEncryptedTenantId();
        var command = new CreateCustomerAccountSubscriptionCommand(
            encTenantId,
            request.CustomerAccountId,
            request.TenantPlanId,
            request.BillingCycle,
            request.IsAutoRenew,
            request.Notes,
            request.PromotionCode
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created($"/api/v1/customer-account-subscriptions/{result.Value}", new { id = result.Value });
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: CANCEL
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Cancel a customer account subscription.</summary>
    [HttpPost("{id}/cancel")]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(
        string id,
        [FromBody] CancelCustomerAccountSubscriptionBodyRequest? request = null,
        CancellationToken ct = default
    )
    {
        var command = new CancelCustomerAccountSubscriptionCommand(
            id,
            GetEncryptedTenantId(),
            request?.Reason
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { message = _l["subscription.cancelSuccess"] });
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: RENEW (Manual)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Manually renew a customer account subscription for one more billing cycle.</summary>
    [HttpPost("{id}/renew")]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Renew(string id, CancellationToken ct = default)
    {
        var command = new RenewCustomerAccountSubscriptionCommand(id, GetEncryptedTenantId());
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { message = _l["subscription.renewSuccess"] });
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // USER: CHANGE PLAN (Upgrade / Downgrade)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>Change a user's plan (upgrade or downgrade). Cancels old subscription and creates a new one.</summary>
    [HttpPost("{id}/change-plan")]
    [OperationalUserOnly]
    [PermissionRequired("customer_account_subscriptions.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ChangePlan(
        string id,
        [FromBody] ChangeCustomerAccountPlanBodyRequest body,
        CancellationToken ct = default
    )
    {
        var command = new ChangeCustomerAccountPlanCommand(
            CurrentSubscriptionId: id,
            TenantId: GetEncryptedTenantId(),
            NewTenantPlanId: body.NewTenantPlanId,
            BillingCycle: body.BillingCycle,
            Reason: body.Reason
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { id = result.Value, message = "Plan changed successfully." });
    }
}

/// <summary>Optional body for cancel endpoint (reason is optional).</summary>
/// <summary>
/// Represents the CancelCustomerAccountSubscriptionBodyRequest type.
/// </summary>
public sealed record CancelCustomerAccountSubscriptionBodyRequest(string? Reason);

/// <summary>Body for change-plan endpoint.</summary>
/// <summary>
/// Represents the ChangeCustomerAccountPlanBodyRequest type.
/// </summary>
public sealed record ChangeCustomerAccountPlanBodyRequest(
    string NewTenantPlanId,
    string BillingCycle,
    string? Reason = null
);
