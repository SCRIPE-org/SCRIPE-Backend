using Core.Application.Abstractions;
using Marketplace.Application;
using Marketplace.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Marketplace.Application.Tests;

public class MarketplaceEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsDeveloperProfile_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new MarketplaceEntityTypeCatalog().Register(registry);

        var item = registry.Get("marketplace.developer-profile");
        Assert.NotNull(item);
        Assert.Equal("Marketplace", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new MarketplaceEntityExistenceChecker(null!);
        Assert.Equal(["marketplace.developer-profile"], checker.HandledKeys);
    }
}
