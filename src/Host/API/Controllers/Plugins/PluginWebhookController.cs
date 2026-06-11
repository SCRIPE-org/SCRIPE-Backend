
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Commands.PluginDataStore;
using Core.Application.Common;
using Plugins.Application.DTOs;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Webhook Subscription API — Tier 2 plugins subscribe to platform events.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/events")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginWebhookController(ISender mediator, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Subscribe a Tier 2 plugin to a platform event. Tenant resolved from JWT.</summary>
    [HttpPost("subscribe")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeWebhookRequest request, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var command = new SubscribePluginWebhookCommand(
            request.InstallationId, tenantId, request.EventType, request.CallbackUrl);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created(string.Empty, new { id = result.Value });
    }

    /// <summary>Unsubscribe a Tier 2 plugin from a platform event. Tenant resolved from JWT.</summary>
    [HttpDelete("{subscriptionId:guid}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Unsubscribe(Guid subscriptionId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var command = new UnsubscribePluginWebhookCommand(subscriptionId, tenantId);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
