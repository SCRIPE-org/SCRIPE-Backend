using Core.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Tests.Services;

public sealed class CacheRegistrationTests
{
    [Fact]
    public void Redis_mode_without_a_connection_fails_instead_of_silently_using_memory()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Cache:Mode"] = "Redis" })
            .Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCoreInfrastructure(configuration)
        );

        Assert.Contains(
            "Refusing to silently downgrade",
            exception.Message,
            StringComparison.Ordinal
        );
    }
}
