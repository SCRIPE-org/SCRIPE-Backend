using Core.Application.Abstractions.Seeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Entry point contract for Tier 1 (certified/internal) plugins.
/// Tier 1 plugins implement this interface to hook into the NEXORA DI container.
/// </summary>
public interface IPluginStartup
{
    string PluginKey { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration config);
    IModuleMenuProvider? GetMenuProvider();
    IModulePermissionProvider? GetPermissionProvider();
}
