
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Application.Queries;
using Core.Application.Common;
using Plugins.Application.DTOs;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Data Store API — isolated key-value storage for Tier 2 plugins.
/// Called by Tier 2 plugin servers using their plugin API key.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/data")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginDataStoreController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption
) : ControllerBase
{
    /// <summary>
    /// Get data entries in a namespace for the calling plugin. Tenant resolved from JWT.
    /// Results are paginated (default 100/page) with a hard cap of 100 per page to
    /// prevent unbounded responses for namespaces holding large key counts.
    /// </summary>
    [HttpGet("{installationId}/{ns}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(
        string installationId, string ns,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        if (currentUser.Id is null)
            return Unauthorized(new { error = "Caller identity is required." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return BadRequest(new { error = "Invalid installation ID." });
        var result = await mediator.Send(new GetPluginDataStoreQuery(decryptedInstallationId.Value, tenantId, ns, page, pageSize, currentUser.Id.Value), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Set (upsert) a data entry. Tenant resolved from JWT.</summary>
    [HttpPost("{installationId}/{ns}/{key}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Set(
        string installationId, string ns, string key,
        [FromBody] SetPluginDataRequest request,
        CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        if (currentUser.Id is null)
            return Unauthorized(new { error = "Caller identity is required." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return BadRequest(new { error = "Invalid installation ID." });
        var result = await mediator.Send(
            new SetPluginDataCommand(decryptedInstallationId.Value, tenantId, ns, key, request.ValueJson, currentUser.Id.Value), ct);
        if (!result.IsSuccess) return this.ErrorResult(result.Error);
        return Ok(new { message = "Data stored successfully." });
    }

    /// <summary>Delete a data entry. Tenant resolved from JWT.</summary>
    [HttpDelete("{installationId}/{ns}/{key}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(string installationId, string ns, string key, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        if (currentUser.Id is null)
            return Unauthorized(new { error = "Caller identity is required." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return BadRequest(new { error = "Invalid installation ID." });
        var result = await mediator.Send(new DeletePluginDataCommand(decryptedInstallationId.Value, tenantId, ns, key, currentUser.Id.Value), ct);
        if (!result.IsSuccess) return this.ErrorResult(result.Error);
        return NoContent();
    }
}
