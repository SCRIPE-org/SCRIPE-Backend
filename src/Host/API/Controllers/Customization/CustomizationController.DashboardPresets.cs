using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="CustomizationController"/> returning deterministic HTTP 410 Gone
/// responses for retired dashboard preset endpoints (SCRIPE-832 / UX-DEC-07-D).
/// </summary>
public sealed partial class CustomizationController
{
    private IActionResult DashboardPresetsGone(string message) =>
        StatusCode(
            StatusCodes.Status410Gone,
            new
            {
                statusCode = StatusCodes.Status410Gone,
                errorCode = "Customization.DashboardPresetsRetired",
                message,
                errors = (object?)null,
            }
        );

    /// <summary>
    /// Gets dashboard presets (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because dashboard presets are retired.</returns>
    [HttpGet("dashboard-presets")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> GetDashboardPresets() =>
        Task.FromResult(
            DashboardPresetsGone(
                "Dashboard presets are retired (UX-DEC-07-D). Database tables remain intact pending coordinated cleanup."
            )
        );

    /// <summary>
    /// Saves a dashboard preset (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because dashboard presets are retired.</returns>
    [HttpPost("dashboard-presets/save")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> SaveDashboardPreset() =>
        Task.FromResult(DashboardPresetsGone("Saving dashboard presets is retired (UX-DEC-07-D)."));

    /// <summary>
    /// Applies a dashboard preset (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because dashboard presets are retired.</returns>
    [HttpPost("dashboard-presets/apply")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> ApplyDashboardPreset() =>
        Task.FromResult(
            DashboardPresetsGone("Applying dashboard presets is retired (UX-DEC-07-D).")
        );

    /// <summary>
    /// Deletes a dashboard preset (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="presetId">The encrypted preset identifier.</param>
    /// <returns>HTTP 410 Gone because dashboard presets are retired.</returns>
    [HttpDelete("dashboard-presets/{presetId}")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> DeleteDashboardPreset(string presetId)
    {
        _ = presetId;
        return Task.FromResult(
            DashboardPresetsGone("Deleting dashboard presets is retired (UX-DEC-07-D).")
        );
    }
}
