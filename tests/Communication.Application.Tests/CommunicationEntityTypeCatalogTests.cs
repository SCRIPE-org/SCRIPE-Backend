using Communication.Application;
using Communication.Application.Services;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Communication.Application.Tests;

public class CommunicationEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsMessageTemplate_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new CommunicationEntityTypeCatalog().Register(registry);

        var item = registry.Get("communication.message-template");
        Assert.NotNull(item);
        Assert.Equal("Communication", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new CommunicationEntityExistenceChecker(null!);
        Assert.Equal(["communication.message-template"], checker.HandledKeys);
    }
}
