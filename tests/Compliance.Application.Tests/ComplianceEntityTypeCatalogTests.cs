using Compliance.Application;
using Compliance.Application.Services;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Compliance.Application.Tests;

public class ComplianceEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsDsr_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ComplianceEntityTypeCatalog().Register(registry);

        var item = registry.Get("compliance.dsr");
        Assert.NotNull(item);
        Assert.Equal("Compliance", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsRetentionPolicy_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ComplianceEntityTypeCatalog().Register(registry);

        var item = registry.Get("compliance.retention-policy");
        Assert.NotNull(item);
        Assert.Equal("Compliance", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new ComplianceEntityExistenceChecker(null!, null!, null!);
        Assert.Equal(
            ["compliance.dsr", "compliance.retention-policy", "compliance.data-inventory"],
            checker.HandledKeys
        );
    }
}
