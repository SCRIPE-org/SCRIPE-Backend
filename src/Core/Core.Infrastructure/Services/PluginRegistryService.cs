using Core.Application.Abstractions.Plugins;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Core.Infrastructure.Services;

/// <summary>
/// Default implementation of IPluginRegistry.
/// Manages plugin installation lifecycle with tenant isolation.
/// </summary>
public class PluginRegistryService : IPluginRegistry
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PluginRegistryService> _logger;

    public PluginRegistryService(
        IServiceProvider serviceProvider,
        ILogger<PluginRegistryService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<InstalledPlugin> InstallAsync(string manifestJson, Guid? tenantId, CancellationToken ct = default)
    {
        var manifest = JsonSerializer.Deserialize<PluginManifestDto>(manifestJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("Invalid plugin manifest JSON.");

        var plugin = new InstalledPlugin
        {
            Id = Guid.NewGuid(),
            PluginId = manifest.PluginId,
            Name = manifest.Name,
            Version = manifest.Version,
            Author = manifest.Author,
            Description = manifest.Description,
            ManifestJson = manifestJson,
            Status = PluginStatus.Installing,
            IsEnabled = false,
            ExtensionPoints = string.Join(",", manifest.ExtensionPoints),
            SubscribedEvents = string.Join(",", manifest.SubscribedEvents),
            RequiredPermissionsJson = JsonSerializer.Serialize(manifest.RequiredPermissions),
            TenantId = tenantId,
            IconUrl = manifest.IconUrl,
        };

        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        await dbContext.InstalledPlugins.AddAsync(plugin, ct);
        await dbContext.SaveChangesAsync(ct);

        plugin.Status = PluginStatus.Active;
        plugin.IsEnabled = true;
        await dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Plugin {PluginId} v{Version} installed for tenant {TenantId}",
            manifest.PluginId, manifest.Version, tenantId);

        return plugin;
    }

    public async Task UninstallAsync(Guid pluginId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();

        var plugin = await dbContext.InstalledPlugins.FindAsync([pluginId], ct)
            ?? throw new InvalidOperationException($"Plugin {pluginId} not found.");

        plugin.Status = PluginStatus.Uninstalling;
        plugin.IsEnabled = false;
        await dbContext.SaveChangesAsync(ct);

        // Remove configuration entries
        var configs = await dbContext.PluginConfigurations
            .Where(c => c.InstalledPluginId == pluginId)
            .ToListAsync(ct);
        dbContext.PluginConfigurations.RemoveRange(configs);

        // Soft delete the plugin
        plugin.IsDeleted = true;
        plugin.DeletedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);

        _logger.LogInformation("Plugin {PluginId} uninstalled", pluginId);
    }

    public async Task EnableAsync(Guid pluginId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        var plugin = await dbContext.InstalledPlugins.FindAsync([pluginId], ct)
            ?? throw new InvalidOperationException($"Plugin {pluginId} not found.");

        plugin.IsEnabled = true;
        plugin.Status = PluginStatus.Active;
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task DisableAsync(Guid pluginId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        var plugin = await dbContext.InstalledPlugins.FindAsync([pluginId], ct)
            ?? throw new InvalidOperationException($"Plugin {pluginId} not found.");

        plugin.IsEnabled = false;
        plugin.Status = PluginStatus.Disabled;
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<InstalledPlugin?> GetByIdAsync(Guid pluginId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        return await dbContext.InstalledPlugins
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == pluginId && !p.IsDeleted, ct);
    }

    public async Task<List<InstalledPlugin>> ListAsync(Guid? tenantId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        var query = dbContext.InstalledPlugins.AsNoTracking().Where(p => !p.IsDeleted);
        if (tenantId.HasValue)
            query = query.Where(p => p.TenantId == tenantId.Value);
        return await query.OrderBy(p => p.Name).ToListAsync(ct);
    }

    public async Task UpdateConfigurationAsync(Guid pluginId, Dictionary<string, string> config, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();

        var existing = await dbContext.PluginConfigurations
            .Where(c => c.InstalledPluginId == pluginId)
            .ToListAsync(ct);

        foreach (var (key, value) in config)
        {
            var entry = existing.FirstOrDefault(e => e.Key == key);
            if (entry != null)
            {
                entry.Value = value;
            }
            else
            {
                await dbContext.PluginConfigurations.AddAsync(new PluginConfiguration
                {
                    Id = Guid.NewGuid(),
                    InstalledPluginId = pluginId,
                    Key = key,
                    Value = value,
                }, ct);
            }
        }

        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<Dictionary<string, string>> GetConfigurationAsync(Guid pluginId, CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IPluginDbContext>();
        return await dbContext.PluginConfigurations
            .AsNoTracking()
            .Where(c => c.InstalledPluginId == pluginId)
            .ToDictionaryAsync(c => c.Key, c => c.Value, ct);
    }
}

/// <summary>
/// Minimal DbContext interface for plugin entities.
/// Implemented by the Core or Identity DbContext.
/// </summary>
public interface IPluginDbContext
{
    DbSet<InstalledPlugin> InstalledPlugins { get; }
    DbSet<PluginConfiguration> PluginConfigurations { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
