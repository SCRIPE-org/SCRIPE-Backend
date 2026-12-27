using API.Extensions;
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
using Plugins.Application.Commands.DeprecatePluginDefinition;
using Plugins.Application.Commands.InstallPlugin;
using Plugins.Application.Commands.PublishPluginDefinition;
using Plugins.Application.Commands.RegisterPluginDefinition;
using Plugins.Application.Commands.UninstallPlugin;
using Plugins.Application.Commands.UpdatePluginDefinition;
using Plugins.Application.Commands.UpdatePluginSettings;
using Plugins.Application.Commands.UpgradePlugin;
using Plugins.Application.DTOs;
using Plugins.Application.Queries;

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
    [OperationalUserOnly]
    [PermissionRequired("plugins_catalog.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCatalog(CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new GetPluginCatalogQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get details of a specific plugin</summary>
    [HttpGet("catalog/{id}")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_catalog.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDetails(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid plugin ID.");
        var result = await mediator.Send(new GetPluginDetailsQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>List all plugins installed for the current tenant. Tenant resolved from JWT.</summary>
    [HttpGet("installed")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_installed.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInstalled(CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var result = await mediator.Send(new GetInstalledPluginsQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Install a plugin for a tenant</summary>
    [HttpPost("install")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_catalog.install")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Install(
        [FromBody] InstallPluginRequest request,
        CancellationToken ct
    )
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var userId = currentUser.Id ?? Guid.Empty;
        var decryptedPluginId = idEncryption.TryDecrypt(request.PluginDefinitionId);
        if (decryptedPluginId is null || decryptedPluginId == Guid.Empty)
            return this.BadRequestError("Invalid plugin definition ID.");

        var result = await mediator.Send(
            new InstallPluginCommand(
                decryptedPluginId.Value,
                tenantId,
                userId,
                request.SettingsJson
            ),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/plugins/installed/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Uninstall a plugin from the current tenant. Tenant resolved from JWT.</summary>
    [HttpDelete("installed/{installationId}")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_catalog.uninstall")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Uninstall(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var result = await mediator.Send(
            new UninstallPluginCommand(decryptedInstallationId.Value, tenantId),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Activate a disabled plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/activate")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Activate(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var result = await mediator.Send(
            new ActivatePluginCommand(decryptedInstallationId.Value, tenantId),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Deactivate an active plugin. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/deactivate")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Deactivate(string installationId, CancellationToken ct)
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var result = await mediator.Send(
            new DeactivatePluginCommand(decryptedInstallationId.Value, tenantId),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Upgrade a plugin to a new version. Tenant resolved from JWT.</summary>
    [HttpPost("installed/{installationId}/upgrade")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Upgrade(
        string installationId,
        [FromBody] UpgradePluginRequest request,
        CancellationToken ct
    )
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        var decryptedNewVersionId = idEncryption.TryDecrypt(request.NewVersionId);
        if (
            decryptedInstallationId is null
            || decryptedInstallationId == Guid.Empty
            || decryptedNewVersionId is null
            || decryptedNewVersionId == Guid.Empty
        )
            return this.BadRequestError("Invalid installation or version ID.");
        var result = await mediator.Send(
            new UpgradePluginCommand(
                decryptedInstallationId.Value,
                tenantId,
                decryptedNewVersionId.Value
            ),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>View execution logs for a plugin installation. Tenant resolved from JWT.</summary>
    [HttpGet("installed/{installationId}/logs")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_execution_logs.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLogs(
        string installationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var result = await mediator.Send(
            new GetPluginExecutionLogsQuery(
                decryptedInstallationId.Value,
                tenantId,
                page,
                pageSize
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Update settings JSON for an installed plugin</summary>
    [HttpPut("installed/{installationId}/settings")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_installed.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateSettings(
        string installationId,
        [FromBody] UpdatePluginSettingsRequest request,
        CancellationToken ct
    )
    {
        if (currentUser.EffectiveTenantId is null)
            return this.BadRequestError(
                "A tenant context is required. Please select a tenant first."
            );
        var tenantId = currentUser.EffectiveTenantId.Value;
        var decryptedInstallationId = idEncryption.TryDecrypt(installationId);
        if (decryptedInstallationId is null || decryptedInstallationId == Guid.Empty)
            return this.BadRequestError("Invalid installation ID.");
        var result = await mediator.Send(
            new UpdatePluginSettingsCommand(
                decryptedInstallationId.Value,
                tenantId,
                request.SettingsJson
            ),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>List all plugin definitions (platform user registry view)</summary>
    [HttpGet("definitions")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDefinitions(CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginDefinitionsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a specific plugin definition by ID (platform user detail view)</summary>
    [HttpGet("definitions/{id}")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDefinitionById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid plugin ID.");
        var result = await mediator.Send(new GetPluginDetailsQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Register a new plugin definition (super user / platform team only)</summary>
    [HttpPost("definitions")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterPluginDefinitionRequest request,
        CancellationToken ct
    )
    {
        Guid? developerTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.DeveloperTenantId))
        {
            developerTenantId = idEncryption.TryDecrypt(request.DeveloperTenantId);
            if (developerTenantId is null || developerTenantId == Guid.Empty)
                return this.BadRequestError("Invalid developer tenant ID.");
        }

        var command = new RegisterPluginDefinitionCommand(
            request.Key,
            request.Name,
            request.NameAr,
            request.Description,
            request.DescriptionAr,
            request.Tier,
            request.Scope,
            request.ManifestJson,
            request.IconUrl,
            request.ColorHue,
            request.ColorChroma,
            request.WorkspaceKey,
            request.AssemblyName,
            request.EntryPointType,
            request.BaseUrl,
            request.FrontendUrl,
            request.WebhookUrl,
            developerTenantId
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/plugins/catalog/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Update metadata of an existing plugin definition (platform team only)</summary>
    [HttpPut("definitions/{id}")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDefinition(
        string id,
        [FromBody] UpdatePluginDefinitionRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid plugin definition ID.");
        var command = new UpdatePluginDefinitionCommand(
            decryptedId.Value,
            request.Name,
            request.NameAr,
            request.Description,
            request.DescriptionAr,
            request.Tier,
            request.Scope,
            request.ManifestJson,
            request.IconUrl,
            request.ColorHue,
            request.ColorChroma,
            request.WorkspaceKey,
            request.AssemblyName,
            request.EntryPointType,
            request.BaseUrl,
            request.FrontendUrl,
            request.WebhookUrl
        );
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Soft-delete a plugin definition — fails if active installations exist (platform team only)</summary>
    [HttpDelete("definitions/{id}")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid plugin definition ID.");
        var result = await mediator.Send(new DeletePluginDefinitionCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Publish a plugin definition, making it available in the tenant catalog</summary>
    [HttpPost("definitions/{id}/publish")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.create")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PublishDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid plugin definition ID.");
        var result = await mediator.Send(new PublishPluginDefinitionCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Deprecate a plugin definition — hides from catalog but existing installs remain</summary>
    [HttpPost("definitions/{id}/deprecate")]
    [OperationalUserOnly]
    [PermissionRequired("plugins_definition.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeprecateDefinition(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid plugin definition ID.");
        var result = await mediator.Send(
            new DeprecatePluginDefinitionCommand(decryptedId.Value),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
