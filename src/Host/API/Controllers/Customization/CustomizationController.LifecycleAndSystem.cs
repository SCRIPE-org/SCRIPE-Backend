using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="CustomizationController"/> covering branding publish/rollback lifecycle and system branding defaults.
/// </summary>
public sealed partial class CustomizationController
{
    // ═══════════════════════════════════════════════════════════════
    //  BRANDING LIFECYCLE (Publish / Draft / Reset / Rollback)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Publishes draft branding to live with optimistic concurrency verification.
    /// </summary>
    /// <param name="request">The publish request containing the expected settings version.</param>
    /// <returns>No content when draft branding is published.</returns>
    [HttpPost("settings/publish")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PublishTenantBranding(
        [FromBody] PublishBrandingRequest request
    )
    {
        var command = new PublishTenantBrandingCommand(request.ExpectedVersion);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Discards unpublished draft branding changes for the current tenant.
    /// </summary>
    /// <returns>No content when draft branding is discarded.</returns>
    [HttpDelete("settings/draft")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DiscardDraftBranding()
    {
        var result = await _mediator.Send(new DiscardDraftBrandingCommand());
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Toggles customization safe mode for a tenant (system admin only).
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The safe-mode toggle payload.</param>
    /// <returns>No content when safe mode is updated.</returns>
    [HttpPut("{id}/safe-mode")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ToggleSafeMode(
        string id,
        [FromBody] ToggleSafeModeRequest request
    )
    {
        var command = new ToggleSafeModeCommand(id, request.Enable);
        var result = await _mediator.Send(command);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Rolls back tenant settings to a previous version recorded in the audit log.
    /// </summary>
    /// <param name="targetVersion">The target historical version number.</param>
    /// <returns>No content when rollback succeeds.</returns>
    [HttpPost("settings/rollback/{targetVersion:int}")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RollbackTenantSettings(int targetVersion)
    {
        var result = await _mediator.Send(new RollbackTenantSettingsCommand(targetVersion));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Resets draft branding to Published, GlobalDefault, or FactoryDefault baseline.
    /// </summary>
    /// <param name="request">The reset baseline specification.</param>
    /// <returns>No content when branding reset succeeds.</returns>
    [HttpPost("settings/reset")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetBranding([FromBody] ResetBrandingRequest request)
    {
        if (!Enum.TryParse<ResetType>(request.Type, true, out var resetType))
            return this.BadRequestError(
                "Invalid reset type. Valid values: Published, GlobalDefault, FactoryDefault"
            );

        var result = await _mediator.Send(new ResetBrandingToDefaultCommand(resetType));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════════
    //  SETTINGS AUDIT LOG
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets settings version history for the current tenant.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of entries per page, clamped to 1..100.</param>
    /// <returns>A paginated list of settings audit log entries.</returns>
    [HttpGet("settings/audit-log")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(typeof(PagedResult<SettingsAuditLogEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettingsAuditLog(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(new GetSettingsAuditLogQuery(page, pageSize));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════════
    //  SYSTEM SETTINGS (Platform-wide defaults)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets platform-wide system settings including defaults, layout catalog, and slot registry (system admin only).
    /// </summary>
    /// <returns>The platform system settings response.</returns>
    [HttpGet("system/settings")]
    [PermissionRequired("system_settings.view")]
    [ProducesResponseType(typeof(SystemSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSystemSettings()
    {
        var result = await _mediator.Send(new GetSystemSettingsQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates platform-wide system settings (system admin only).
    /// </summary>
    /// <param name="request">The system settings update command payload.</param>
    /// <returns>No content when system settings are updated.</returns>
    [HttpPut("system/settings")]
    [PermissionRequired("system_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateSystemSettings(
        [FromBody] UpdateSystemSettingsCommand request
    )
    {
        var result = await _mediator.Send(request);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════════
    //  OPERATIONAL USER PERSONAL SETTINGS
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets the current operational user's personal dashboard preferences.
    /// </summary>
    /// <returns>The operational user personal settings response.</returns>
    [HttpGet("users/settings")]
    [ProducesResponseType(typeof(AdminSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentAdminSettings()
    {
        var result = await _mediator.Send(new GetCurrentAdminSettingsQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the current operational user's personal dashboard preferences.
    /// </summary>
    /// <param name="request">The operational user settings update command payload.</param>
    /// <returns>No content when preferences are updated.</returns>
    [HttpPut("users/settings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateCurrentAdminSettings(
        [FromBody] UpdateCurrentAdminSettingsCommand request
    )
    {
        var result = await _mediator.Send(request);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
