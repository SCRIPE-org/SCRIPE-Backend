using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using WorkManagement.Application.Services;
using Xunit;

namespace WorkManagement.Application.Tests;

public class WorkManagementEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsWorkItem_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new WorkManagementEntityTypeCatalog().Register(registry);

        var item = registry.Get("workmanagement.work-item");
        Assert.NotNull(item);
        Assert.Equal("WorkManagement", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new WorkManagementEntityExistenceChecker(null!);
        Assert.Equal(["workmanagement.work-item"], checker.HandledKeys);
    }
}
