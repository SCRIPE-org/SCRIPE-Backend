using Core.Application.Abstractions;
using Media.Application;
using Media.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Media.Application.Tests;

public class MediaEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsMedias_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new MediaEntityTypeCatalog().Register(registry);

        var item = registry.Get("media.medias");
        Assert.NotNull(item);
        Assert.Equal("Media", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsFile_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new MediaEntityTypeCatalog().Register(registry);

        var item = registry.Get("media.file");
        Assert.NotNull(item);
        Assert.Equal("Media", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new MediaEntityExistenceChecker(null!, null!);
        Assert.Equal(
            ["media.medias", "media.file"],
            checker.HandledKeys
        );
    }
}
