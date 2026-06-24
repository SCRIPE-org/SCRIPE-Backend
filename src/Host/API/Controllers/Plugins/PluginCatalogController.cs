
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
public class PluginCatalogController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption
) : ControllerBase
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
    [HttpGet("catalog/{id}")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetails(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new GetPluginDetailsQuery(decryptedId), ct);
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
    public async Task<IActionResult> Install([FromBody] InstallPluginRequest request, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var userId = currentUser.Id ?? Guid.Empty;
        var decryptedPluginId = idEncryption.Decrypt(request.PluginDefinitionId);

        var result = await mediator.Send(new InstallPluginCommand(decryptedPluginId, tenantId, userId, request.SettingsJson), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/plugins/installed/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Uninstall a plugin from the current tenant. Tenant resolved from JWT.</summary>
    [HttpDelete("installed/{installationId}")]
    [AdminOnly]
    [PermissionRequired("plugins_catalog.uninstall")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Uninstall(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var result = await mediator.Send(new UninstallPluginCommand(decryptedInstallationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Activate a disabled plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/activate")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Activate(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var result = await mediator.Send(new ActivatePluginCommand(decryptedInstallationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Deactivate an active plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/deactivate")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Deactivate(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var result = await mediator.Send(new DeactivatePluginCommand(decryptedInstallationId, tenantId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Upgrade a plugin to a new version. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/upgrade")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upgrade(string installationId, [FromBody] UpgradePluginRequest request, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var decryptedNewVersionId = idEncryption.Decrypt(request.NewVersionId);
        var result = await mediator.Send(new UpgradePluginCommand(decryptedInstallationId, tenantId, decryptedNewVersionId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>View execution logs for a plugin installation. Tenant resolved from JWT.</summary>
    [HttpGet("installed/{installationId}/logs")]
    [AdminOnly]
    [PermissionRequired("plugins_execution_logs.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLogs(string installationId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var result = await mediator.Send(new GetPluginExecutionLogsQuery(decryptedInstallationId, tenantId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update settings JSON for an installed plugin</summary>
    [HttpPut("installed/{installationId}/settings")]
    [AdminOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(string installationId, [FromBody] UpdatePluginSettingsRequest request, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return BadRequest(new { error = "A tenant context is required. Please select a tenant first." });
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.Decrypt(installationId);
        var result = await mediator.Send(new UpdatePluginSettingsCommand(decryptedInstallationId, tenantId, request.SettingsJson), ct);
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
    [HttpGet("definitions/{id}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDefinitionById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new GetPluginDetailsQuery(decryptedId), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Register a new plugin definition (super admin / platform team only)</summary>
    [HttpPost("definitions")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterPluginDefinitionRequest request, CancellationToken ct)
    {
        Guid? developerTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.DeveloperTenantId))
        {
            developerTenantId = idEncryption.Decrypt(request.DeveloperTenantId);
        }

        var command = new RegisterPluginDefinitionCommand(
            request.Key, request.Name, request.NameAr, request.Description, request.DescriptionAr,
            request.Tier, request.Scope, request.ManifestJson, request.IconUrl,
            request.ColorHue, request.ColorChroma, request.WorkspaceKey,
            request.AssemblyName, request.EntryPointType,
            request.BaseUrl, request.FrontendUrl, request.WebhookUrl, developerTenantId);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/plugins/catalog/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Update metadata of an existing plugin definition (platform team only)</summary>
    [HttpPut("definitions/{id}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDefinition(string id, [FromBody] UpdatePluginDefinitionRequest request, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var command = new UpdatePluginDefinitionCommand(
            decryptedId, request.Name, request.NameAr, request.Description, request.DescriptionAr,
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
    [HttpDelete("definitions/{id}")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new DeletePluginDefinitionCommand(decryptedId), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Publish a plugin definition, making it available in the tenant catalog</summary>
    [HttpPost("definitions/{id}/publish")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new PublishPluginDefinitionCommand(decryptedId), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Deprecate a plugin definition — hides from catalog but existing installs remain</summary>
    [HttpPost("definitions/{id}/deprecate")]
    [AdminOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeprecateDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new DeprecatePluginDefinitionCommand(decryptedId), ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
