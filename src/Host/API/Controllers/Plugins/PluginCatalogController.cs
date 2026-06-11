
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Commands.ActivatePlugin;
using Plugins.Application.Commands.DeactivatePlugin;
using Plugins.Application.Commands.DeletePluginDefinition;
using Plugins.Application.Commands.InstallPlugin;
using Plugins.Application.Commands.PublishPluginDefinition;
using Plugins.Application.Commands.DeprecatePluginDefinition;
using Plugins.Application.Commands.RegisterPluginDefinition;
using Plugins.Application.Commands.UninstallPlugin;
using Plugins.Application.Commands.UpdatePluginDefinition;
using Plugins.Application.Commands.UpdatePluginSettings;
using Plugins.Application.Commands.UpgradePlugin;
using Plugins.Application.DTOs;
using Plugins.Application.Queries;
using Core.Application.Common;
namespace API.Controllers.Plugins;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/plugins")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginCatalogController(ISender mediator, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Browse published plugins in the catalog. Tenant resolved from JWT.</summary>
    [HttpGet("catalog")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCatalog(CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new GetPluginCatalogQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get details of a specific plugin</summary>
    [HttpGet("catalog/{id:guid}")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginDetailsQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>List all plugins installed for the current tenant. Tenant resolved from JWT.</summary>
    [HttpGet("installed")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInstalled(CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new GetInstalledPluginsQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Install a plugin for a tenant</summary>
    [HttpPost("install")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.install")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Install([FromBody] InstallPluginCommand command, CancellationToken ct)
    {
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/plugins/installed/{result.Value}", new { id = result.Value });
    }

    /// <summary>Uninstall a plugin from the current tenant. Tenant resolved from JWT.</summary>
    [HttpDelete("installed/{installationId:guid}")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.uninstall")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Uninstall(Guid installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new UninstallPluginCommand(installationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Activate a disabled plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId:guid}/activate")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Activate(Guid installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new ActivatePluginCommand(installationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Deactivate an active plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId:guid}/deactivate")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Deactivate(Guid installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new DeactivatePluginCommand(installationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Upgrade a plugin to a new version. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId:guid}/upgrade")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upgrade(Guid installationId, [FromBody] UpgradePluginRequest request, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new UpgradePluginCommand(installationId, tenantId, request.NewVersionId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>View execution logs for a plugin installation. Tenant resolved from JWT.</summary>
    [HttpGet("installed/{installationId:guid}/logs")]
    [AdminOnly]
    [PermissionRequired("plugins_execution_logs.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLogs(Guid installationId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new GetPluginExecutionLogsQuery(installationId, tenantId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update settings JSON for an installed plugin</summary>
    [HttpPut("installed/{installationId:guid}/settings")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(Guid installationId, [FromBody] UpdatePluginSettingsCommand command, CancellationToken ct)
    {
        if (installationId != command.InstallationId)
            return BadRequest(new { error = "Route ID does not match body installation ID." });
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>List all plugin definitions (platform admin registry view)</summary>
    [HttpGet("definitions")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDefinitions(CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginDefinitionsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a specific plugin definition by ID (platform admin detail view)</summary>
    [HttpGet("definitions/{id:guid}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDefinitionById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginDetailsQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Register a new plugin definition (super admin / platform team only)</summary>
    [HttpPost("definitions")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterPluginDefinitionCommand command, CancellationToken ct)
    {
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/plugins/catalog/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update metadata of an existing plugin definition (platform team only)</summary>
    [HttpPut("definitions/{id:guid}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDefinition(Guid id, [FromBody] UpdatePluginDefinitionRequest request, CancellationToken ct)
    {
        var command = new UpdatePluginDefinitionCommand(
            id, request.Name, request.NameAr, request.Description, request.DescriptionAr,
            request.Tier, request.Scope, request.ManifestJson, request.IconUrl,
            request.ColorHue, request.ColorChroma, request.WorkspaceKey,
            request.AssemblyName, request.EntryPointType,
            request.BaseUrl, request.FrontendUrl, request.WebhookUrl);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Soft-delete a plugin definition — fails if active installations exist (platform team only)</summary>
    [HttpDelete("definitions/{id:guid}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDefinition(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeletePluginDefinitionCommand(id), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Publish a plugin definition, making it available in the tenant catalog</summary>
    [HttpPost("definitions/{id:guid}/publish")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishDefinition(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new PublishPluginDefinitionCommand(id), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Deprecate a plugin definition — hides from catalog but existing installs remain</summary>
    [HttpPost("definitions/{id:guid}/deprecate")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeprecateDefinition(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeprecatePluginDefinitionCommand(id), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
