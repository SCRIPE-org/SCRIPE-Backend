using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Queries;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Zero-secret webhook dashboard summary and non-PII owner-option endpoints
/// supporting the flagship webhooks command center.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/webhooks")]
[BelongsToModule("Integrations")]
[Resource("webhooks")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class WebhookDashboardController(ISender mediator, ICurrentUser currentUser)
    : ControllerBase
{
    /// <summary>
    /// Gets KPI counts, gap-filled daily delivery trend, top 5 endpoint rankings
    /// (scheme+host only), and per-endpoint usage meters scoped to the caller's tenant boundary.
    /// </summary>
    [HttpGet("dashboard-summary")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookDashboardSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetDashboardSummary(
        [FromQuery] int days = 30,
        [FromQuery] string? environment = null,
        CancellationToken ct = default
    )
    {
        if (environment is not null && !WebhookEnvironmentExtensions.TryParseStrict(environment, out _))
        {
            return this.ErrorResult(
                Error.Validation(
                    "Webhook.InvalidEnvironment",
                    "Environment must be Production, Staging, or Development."
                )
            );
        }

        var result = await mediator.Send(
            new GetWebhookDashboardSummaryQuery(days, environment),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Alias route for <see cref="GetDashboardSummary"/> matching the command center <c>/summary</c> path.
    /// </summary>
    [HttpGet("summary")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookDashboardSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> GetSummary(
        [FromQuery] int days = 30,
        [FromQuery] string? environment = null,
        CancellationToken ct = default
    ) => GetDashboardSummary(days, environment, ct);

    /// <summary>
    /// Returns cross-endpoint recent webhook delivery attempts scoped to the caller's tenant boundary.
    /// Strictly omits payloads, headers, response bodies, and raw URL query strings.
    /// </summary>
    [HttpGet("deliveries/recent")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(WebhookRecentDeliveryListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetRecentDeliveries(
        [FromQuery] string status = "all",
        [FromQuery] int limit = 20,
        [FromQuery] string? environment = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetRecentWebhookDeliveriesQuery(status, limit, environment),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Returns redacted lifecycle audit events for a single webhook subscription.
    /// </summary>
    [HttpGet("{id}/audit")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(IReadOnlyList<WebhookAuditEventDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAuditTimeline(
        string id,
        [FromQuery] int limit = 20,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetWebhookAuditTimelineQuery(id, limit), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Lists active same-tenant members eligible for assignment as a webhook's operational owner.
    /// Requires <c>webhooks.create</c> or <c>webhooks.update</c>; intentionally omits email addresses.
    /// </summary>
    [HttpGet("owner-options")]
    [PermissionRequired("webhooks.view")]
    [ProducesResponseType(typeof(IReadOnlyList<WebhookOwnerOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOwnerOptions(
        [FromQuery] string? search = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default
    )
    {
        if (currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return this.ErrorResult(
                Error.Unauthorized(
                    ErrorCodes.NotAuthenticated,
                    "A tenant context is required."
                )
            );
        }

        if (
            !currentUser.HasPermission("webhooks.create")
            && !currentUser.HasPermission("webhooks.update")
        )
        {
            return this.ErrorResult(
                Error.Forbidden(
                    "Webhook.OwnerOptionsForbidden",
                    "Creating or updating webhooks is required to list owner options."
                )
            );
        }

        var result = await mediator.Send(
            new GetWebhookOwnerOptionsQuery(tenantId, search, take),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
