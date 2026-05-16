using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Domain.Entities;
using Core.Application.Common;

namespace API.Controllers.Plugins;

public record SubscribeWebhookRequest(Guid InstallationId, Guid TenantId, string EventType, string CallbackUrl);

/// <summary>
/// Plugin Webhook Subscription API — Tier 2 plugins subscribe to platform events.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/events")]
[Authorize]
[BelongsToModule("Plugins")]
public class PluginWebhookController(ISender mediator) : ControllerBase
{
    /// <summary>Subscribe a Tier 2 plugin to a platform event</summary>
    [HttpPost("subscribe")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeWebhookRequest request, CancellationToken ct)
    {
        var command = new SubscribePluginWebhookCommand(
            request.InstallationId, request.TenantId, request.EventType, request.CallbackUrl);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created(string.Empty, new { id = result.Value });
    }

    /// <summary>Unsubscribe a Tier 2 plugin from a platform event</summary>
    [HttpDelete("{subscriptionId:guid}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Unsubscribe(Guid subscriptionId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var command = new UnsubscribePluginWebhookCommand(subscriptionId, tenantId);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
