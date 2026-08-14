using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Plugins.Application;
using Plugins.Application.Services;
using Xunit;

namespace Plugins.Application.Tests;

public class PluginsEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsInstallation_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new PluginsEntityTypeCatalog().Register(registry);

        var item = registry.Get("plugins.installation");
        Assert.NotNull(item);
        Assert.Equal("Plugins", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new PluginsEntityExistenceChecker(null!, null!);
        Assert.Equal(["plugins.installation", "plugins.definition"], checker.HandledKeys);
    }
}
