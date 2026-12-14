using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.DTOs.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="CustomizationController"/> covering dashboard preset management.
/// </summary>
public sealed partial class CustomizationController
{
    // ═══════════════════════════════════════════════════════════════
    //  DASHBOARD PRESETS (M11 Dashboard Builder)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets all dashboard presets visible to the current tenant (system and tenant-owned).
    /// </summary>
    /// <returns>The list of visible dashboard presets.</returns>
    [HttpGet("dashboard-presets")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(typeof(List<DashboardPresetListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDashboardPresets()
    {
        var query =
            new global::Identity.Application.Queries.DashboardPreset.GetDashboardPresetsQuery();
        var result = await _mediator.Send(query);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Saves the current tenant's dashboard theme as a named preset.
    /// </summary>
    /// <param name="request">The dashboard preset creation payload.</param>
    /// <returns>An object containing the encrypted identifier of the saved preset.</returns>
    [HttpPost("dashboard-presets/save")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveDashboardPreset(
        [FromBody] SaveDashboardPresetRequest request
    )
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.SaveDashboardPresetCommand(
                request.Name,
                request.Description,
                request.Category,
                request.AccentColor,
                request.TagsJson
            );

        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result, id => new { id });
    }

    /// <summary>
    /// Applies a dashboard preset to the current tenant's dashboard settings.
    /// </summary>
    /// <param name="request">The preset application payload.</param>
    /// <returns>No content when the preset is applied.</returns>
    [HttpPost("dashboard-presets/apply")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApplyDashboardPreset(
        [FromBody] ApplyDashboardPresetRequest request
    )
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.ApplyDashboardPresetCommand(
                request.PresetId
            );

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }
        return NoContent();
    }

    /// <summary>
    /// Deletes a tenant-owned dashboard preset (system presets cannot be deleted).
    /// </summary>
    /// <param name="presetId">The encrypted preset identifier.</param>
    /// <returns>No content when the preset is deleted.</returns>
    [HttpDelete("dashboard-presets/{presetId}")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDashboardPreset(string presetId)
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.DeleteDashboardPresetCommand(
                presetId
            );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }
        return NoContent();
    }
}
