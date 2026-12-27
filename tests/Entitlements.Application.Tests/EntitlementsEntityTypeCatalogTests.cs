using Core.Application.Abstractions;
using Entitlements.Application;
using Entitlements.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Entitlements.Application.Tests;

public class EntitlementsEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsTenantPlan_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new EntitlementsEntityTypeCatalog().Register(registry);

        var item = registry.Get("entitlements.tenant-plan");
        Assert.NotNull(item);
        Assert.Equal("Entitlements", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsTenantFeatureDefinition_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new EntitlementsEntityTypeCatalog().Register(registry);

        var item = registry.Get("entitlements.tenant-feature-definition");
        Assert.NotNull(item);
        Assert.Equal("Entitlements", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsCustomerAccountSubscription_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new EntitlementsEntityTypeCatalog().Register(registry);

        var item = registry.Get("entitlements.customer-account-subscription");
        Assert.NotNull(item);
        Assert.Equal("Entitlements", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsTenantPaymentGateway_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new EntitlementsEntityTypeCatalog().Register(registry);

        var item = registry.Get("entitlements.tenant-payment-gateway");
        Assert.NotNull(item);
        Assert.Equal("Entitlements", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsTenantPlanPromotion_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new EntitlementsEntityTypeCatalog().Register(registry);

        var item = registry.Get("entitlements.tenant-plan-promotion");
        Assert.NotNull(item);
        Assert.Equal("Entitlements", item!.OwningModule);
        Assert.Equal("tenant_plan_promotions", item.PermissionResource);
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new EntitlementsEntityExistenceChecker(
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!
        );
        Assert.Equal(
            [
                "entitlements.tenant-plan",
                "entitlements.tenant-plan-promotion",
                "entitlements.tenant-feature-definition",
                "entitlements.customer-account-subscription",
                "entitlements.tenant-payment-gateway",
                "entitlements.onboarding-question",
                "entitlements.onboarding-rule",
            ],
            checker.HandledKeys
        );
    }
}
