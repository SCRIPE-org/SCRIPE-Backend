using AstraFlow.Assertions;
using Core.Application.Services;
using Xunit;

namespace Core.Application.Tests.Services;

public sealed class EntityTypeRegistryTests
{
    private readonly EntityTypeRegistry _registry = new();

    [Fact]
    public void Register_ShouldStorePermissionResource()
    {
        _registry.Register("test.thing", "TestModule", "Thing", "شيء", "things");

        var item = _registry.Get("test.thing");

        item.Should().NotBeNull();
        item!.PermissionResource.Should().Be("things");
    }

    [Fact]
    public void Register_ShouldThrow_WhenPermissionResourceIsNull()
    {
        var act = () => _registry.Register("test.thing", "TestModule", "Thing", "شيء", null!);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Register_ShouldThrow_WhenPermissionResourceIsEmpty()
    {
        var act = () => _registry.Register("test.thing", "TestModule", "Thing", "شيء", "");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Register_ShouldThrow_WhenPermissionResourceIsWhitespace()
    {
        var act = () => _registry.Register("test.thing", "TestModule", "Thing", "شيء", "   ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Register_ShouldBeIdempotent_FirstRegistrationWins()
    {
        _registry.Register("test.thing", "TestModule", "Thing", "شيء", "things");
        _registry.Register("test.thing", "OtherModule", "Other", "آخر", "others");

        _registry.Get("test.thing")!.PermissionResource.Should().Be("things");
    }
}
