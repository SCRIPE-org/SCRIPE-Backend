using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Features.Webhooks.Queries;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Webhook management endpoints — CRUD subscriptions, delivery logs, and test ping.
/// Secured with permission-based access control.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[OperationalUserOnly]
[BelongsToModule("Integrations")]
[EnableRateLimiting("per-user")]
public class WebhooksController : ControllerBase
{
    private readonly ISender _mediator;

    public WebhooksController(ISender mediator) => _mediator = mediator;

    // ─── Queries ──────────────────────────────────────────────────

    /// <summary>
    /// Get paginated list of webhook subscriptions.
    /// </summary>
    [HttpGet]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookSubscriptionListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubscriptions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? environment = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetWebhookSubscriptionsQuery(page, pageSize, search, isActive, environment)
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a single webhook subscription by ID.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookSubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubscription(string id)
    {
        var result = await _mediator.Send(new GetWebhookSubscriptionByIdQuery(id));

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get delivery logs for a subscription.
    /// </summary>
    [HttpGet("{id}/logs")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookDeliveryLogListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDeliveryLogs(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool? isSuccess = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetWebhookDeliveryLogsQuery(id, page, pageSize, isSuccess)
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get the catalog of all available webhook event types.
    /// </summary>
    [HttpGet("events")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(IReadOnlyList<WebhookEventTypeItem>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailableEvents()
    {
        var result = await _mediator.Send(new GetAvailableWebhookEventsQuery());

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Commands ─────────────────────────────────────────────────

    /// <summary>
    /// Create a new webhook subscription.
    /// </summary>
    [HttpPost]
    [PermissionRequired("webhooks.create")]
    [ProducesResponseType(typeof(WebhookSubscriptionResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateSubscription([FromBody] CreateWebhookRequest request)
    {
        var result = await _mediator.Send(
            new CreateWebhookSubscriptionCommand(
                request.Url,
                request.Description,
                request.Events,
                request.Scope,
                request.MaxRetries,
                request.MaxConsecutiveFailures,
                request.Name,
                request.Environment,
                request.UseCase,
                request.IconKey,
                request.IconColor,
                request.OwnerUserId
            )
        );

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetSubscription), new { id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing webhook subscription.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("webhooks.update")]
    public async Task<IActionResult> UpdateSubscription(
        string id,
        [FromBody] UpdateWebhookRequest request
    )
    {
        var result = await _mediator.Send(
            new UpdateWebhookSubscriptionCommand(
                id,
                request.Url,
                request.Description,
                request.Events,
                request.Scope,
                request.MaxRetries,
                request.MaxConsecutiveFailures,
                request.Name,
                request.UseCase,
                request.IconKey,
                request.IconColor,
                request.OwnerUserId
            )
        );

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a webhook subscription and all its delivery logs.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("webhooks.delete")]
    public async Task<IActionResult> DeleteSubscription(string id)
    {
        var result = await _mediator.Send(new DeleteWebhookSubscriptionCommand(id));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Toggle a webhook subscription active/inactive.
    /// </summary>
    [HttpPatch("{id}/toggle")]
    [PermissionRequired("webhooks.update")]
    public async Task<IActionResult> ToggleSubscription(string id)
    {
        var result = await _mediator.Send(new ToggleWebhookSubscriptionCommand(id));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Rotate the HMAC signing secret (24h grace period for old secret).
    /// </summary>
    [HttpPost("{id}/rotate-secret")]
    [PermissionRequired("webhooks.update")]
    [ProducesResponseType(typeof(WebhookSubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RotateSecret(string id)
    {
        var result = await _mediator.Send(new RotateWebhookSecretCommand(id));

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Send a test ping to a webhook subscription.
    /// </summary>
    [HttpPost("{id}/test")]
    [PermissionRequired("webhooks.update")]
    [ProducesResponseType(typeof(WebhookTestResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> TestSubscription(string id)
    {
        var result = await _mediator.Send(new TestWebhookSubscriptionCommand(id));

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Analytics ────────────────────────────────────────────────

    /// <summary>
    /// Get system-wide webhook health summary.
    /// </summary>
    [HttpGet("health")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookHealthSummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHealthSummary()
    {
        var result = await _mediator.Send(new GetWebhookHealthSummaryQuery());

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get delivery analytics for a specific webhook subscription.
    /// </summary>
    [HttpGet("{id}/analytics")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAnalytics(string id, [FromQuery] int days = 30)
    {
        var result = await _mediator.Send(new GetWebhookAnalyticsQuery(id, days));

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Dead Letter Queue ────────────────────────────────────────

    /// <summary>
    /// Get paginated dead-lettered delivery logs for a subscription.
    /// </summary>
    [HttpGet("{id}/dead-letters")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookDeliveryLogListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDeadLetters(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(new GetWebhookDeadLettersQuery(id, page, pageSize));

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Replay a single dead-lettered delivery log.
    /// </summary>
    [HttpPost("dead-letters/{logId}/replay")]
    [PermissionRequired("webhooks.update")]
    public async Task<IActionResult> ReplayDeadLetter(string logId)
    {
        var result = await _mediator.Send(new ReplayDeadLetterCommand(logId));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Replay all dead-lettered delivery logs for a subscription.
    /// </summary>
    [HttpPost("{id}/dead-letters/replay-all")]
    [PermissionRequired("webhooks.update")]
    public async Task<IActionResult> ReplayAllDeadLetters(string id)
    {
        var result = await _mediator.Send(new ReplayAllDeadLettersCommand(id));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ─── Bulk Operations ──────────────────────────────────────────

    /// <summary>
    /// Bulk toggle all webhook subscriptions (pause/resume for maintenance).
    /// </summary>
    [HttpPost("bulk-toggle")]
    [PermissionRequired("webhooks.update")]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BulkToggle([FromBody] BulkToggleWebhookRequest request)
    {
        var result = await _mediator.Send(new BulkToggleWebhooksCommand(request.IsActive));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
