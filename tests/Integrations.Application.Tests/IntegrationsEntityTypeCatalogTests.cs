using Core.Application.Abstractions;
using Integrations.Application;
using Integrations.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integrations.Application.Tests;

public class IntegrationsEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsApiKey_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IntegrationsEntityTypeCatalog().Register(registry);

        var item = registry.Get("integrations.api-key");
        Assert.NotNull(item);
        Assert.Equal("Integrations", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsWebhookSubscription_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IntegrationsEntityTypeCatalog().Register(registry);

        var item = registry.Get("integrations.webhook-subscription");
        Assert.NotNull(item);
        Assert.Equal("Integrations", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new IntegrationsEntityExistenceChecker(null!, null!);
        Assert.Equal(
            ["integrations.api-key", "integrations.webhook-subscription"],
            checker.HandledKeys
        );
    }
}
