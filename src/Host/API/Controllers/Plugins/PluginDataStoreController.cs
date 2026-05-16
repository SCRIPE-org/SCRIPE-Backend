using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Plugins.Application.Commands.PluginDataStore;
using Plugins.Application.Queries;
using Core.Application.Common;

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
public class PluginDataStoreController(ISender mediator) : ControllerBase
{
    /// <summary>Get all data entries in a namespace for the calling plugin</summary>
    [HttpGet("{installationId:guid}/{ns}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid installationId, string ns, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginDataStoreQuery(installationId, tenantId, ns), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Set (upsert) a data entry</summary>
    [HttpPost("{installationId:guid}/{ns}/{key}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Set(
        Guid installationId, string ns, string key,
        [FromBody] SetPluginDataRequest request,
        CancellationToken ct)
    {
        var result = await mediator.Send(
            new SetPluginDataCommand(installationId, request.TenantId, ns, key, request.ValueJson), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Ok(new { message = "Data stored successfully." });
    }

    /// <summary>Delete a data entry</summary>
    [HttpDelete("{installationId:guid}/{ns}/{key}")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(Guid installationId, string ns, string key, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var result = await mediator.Send(new DeletePluginDataCommand(installationId, tenantId, ns, key), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}

public record SetPluginDataRequest(string ValueJson, Guid TenantId);
