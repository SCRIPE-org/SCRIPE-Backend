using Asp.Versioning;
using Core.Application.Abstractions.Plugins;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Plugins controller — manages plugin marketplace, installation, and configuration.
/// 
/// Permissions:
/// - plugins.view — list installed plugins and marketplace
/// - plugins.install — install new plugins
/// - plugins.configure — update plugin configuration
/// - plugins.uninstall — remove installed plugins
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class PluginsController : ControllerBase
{
    private readonly IPluginRegistry _pluginRegistry;

    public PluginsController(IPluginRegistry pluginRegistry)
    {
        _pluginRegistry = pluginRegistry;
    }

    /// <summary>
    /// List all installed plugins for the current tenant.
    /// </summary>
    [HttpGet]
    [PermissionRequired("plugins.view")]
    public async Task<IActionResult> GetAll([FromQuery] Guid? tenantId, CancellationToken ct)
    {
        var plugins = await _pluginRegistry.ListAsync(tenantId, ct);
        return Ok(plugins.Select(p => new
        {
            p.Id,
            p.PluginId,
            p.Name,
            p.Version,
            p.Author,
            p.Description,
            p.Status,
            p.IsEnabled,
            p.IconUrl,
            p.CreatedAt,
            p.LastHealthCheckAt,
        }));
    }

    /// <summary>
    /// Get plugin details by ID.
    /// </summary>
    [HttpGet("{id:guid}")]
    [PermissionRequired("plugins.view")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var plugin = await _pluginRegistry.GetByIdAsync(id, ct);
        if (plugin == null) return NotFound();
        return Ok(plugin);
    }

    /// <summary>
    /// Install a plugin from manifest JSON.
    /// </summary>
    [HttpPost("install")]
    [PermissionRequired("plugins.install")]
    public async Task<IActionResult> Install([FromBody] InstallPluginRequest request, CancellationToken ct)
    {
        var plugin = await _pluginRegistry.InstallAsync(request.ManifestJson, request.TenantId, ct);
        return CreatedAtAction(nameof(GetById), new { id = plugin.Id }, new { plugin.Id, plugin.PluginId, plugin.Name, plugin.Status });
    }

    /// <summary>
    /// Enable a disabled plugin.
    /// </summary>
    [HttpPost("{id:guid}/enable")]
    [PermissionRequired("plugins.configure")]
    public async Task<IActionResult> Enable(Guid id, CancellationToken ct)
    {
        await _pluginRegistry.EnableAsync(id, ct);
        return NoContent();
    }

    /// <summary>
    /// Disable a plugin without uninstalling.
    /// </summary>
    [HttpPost("{id:guid}/disable")]
    [PermissionRequired("plugins.configure")]
    public async Task<IActionResult> Disable(Guid id, CancellationToken ct)
    {
        await _pluginRegistry.DisableAsync(id, ct);
        return NoContent();
    }

    /// <summary>
    /// Update plugin configuration.
    /// </summary>
    [HttpPut("{id:guid}/config")]
    [PermissionRequired("plugins.configure")]
    public async Task<IActionResult> UpdateConfig(Guid id, [FromBody] Dictionary<string, string> config, CancellationToken ct)
    {
        await _pluginRegistry.UpdateConfigurationAsync(id, config, ct);
        return NoContent();
    }

    /// <summary>
    /// Get plugin configuration.
    /// </summary>
    [HttpGet("{id:guid}/config")]
    [PermissionRequired("plugins.configure")]
    public async Task<IActionResult> GetConfig(Guid id, CancellationToken ct)
    {
        var config = await _pluginRegistry.GetConfigurationAsync(id, ct);
        return Ok(config);
    }

    /// <summary>
    /// Uninstall a plugin.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [PermissionRequired("plugins.uninstall")]
    public async Task<IActionResult> Uninstall(Guid id, CancellationToken ct)
    {
        await _pluginRegistry.UninstallAsync(id, ct);
        return NoContent();
    }
}

public record InstallPluginRequest(string ManifestJson, Guid? TenantId);
