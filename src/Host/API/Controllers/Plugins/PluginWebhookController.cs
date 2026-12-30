using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Abstractions;
using Plugins.Application.Commands.PluginDataStore;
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
public class PluginWebhookController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption
) : ControllerBase
{
    /// <summary>Subscribe a Tier 2 plugin to a platform event. Tenant resolved from JWT.</summary>
    [HttpPost("subscribe")]
    [PluginTokenOnly]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Subscribe(
        [FromBody] SubscribeWebhookRequest request,
        CancellationToken ct
    )
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        if (currentUser.Id is null)
            return this.UnauthorizedError("Caller identity is required.");
        if (!PluginRuntimePermissions.IsPluginTokenPrincipal(currentUser))
            return this.ForbiddenError("A valid plugin-scoped access token is required.");
        var callerInstallationId = PluginRuntimePermissions.ResolvePluginInstallationId(
            currentUser
        );
        if (callerInstallationId is null)
            return this.ForbiddenError("Plugin installation identity is required.");
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(request.InstallationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var command = new SubscribePluginWebhookCommand(
            decryptedInstallationId.Value,
            tenantId,
            request.EventType,
            request.CallbackUrl,
            callerInstallationId.Value
        );
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Created(string.Empty, new { id = idEncryption.Encrypt(result.Value) });
    }

    /// <summary>Unsubscribe a Tier 2 plugin from a platform event. Tenant resolved from JWT.</summary>
    [HttpDelete("{subscriptionId}")]
    [PluginTokenOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unsubscribe(string subscriptionId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        if (currentUser.Id is null)
            return this.UnauthorizedError("Caller identity is required.");
        if (!PluginRuntimePermissions.IsPluginTokenPrincipal(currentUser))
            return this.ForbiddenError("A valid plugin-scoped access token is required.");
        var callerInstallationId = PluginRuntimePermissions.ResolvePluginInstallationId(
            currentUser
        );
        if (callerInstallationId is null)
            return this.ForbiddenError("Plugin installation identity is required.");
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedSubscriptionId = idEncryption.TryDecrypt(subscriptionId);
        if (decryptedSubscriptionId is null || decryptedSubscriptionId == Guid.Empty)
            return this.BadRequestError("Invalid subscription ID.");
        var command = new UnsubscribePluginWebhookCommand(
            decryptedSubscriptionId.Value,
            tenantId,
            callerInstallationId.Value
        );
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
