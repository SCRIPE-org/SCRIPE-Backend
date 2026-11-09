using API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace API.UnitTests.Configuration;

public sealed class ProductionReplayCacheConfigurationTests
{
    [Fact]
    public void Production_rejects_process_local_cache_for_replay_protection()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production }
        );
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Cache:Mode"] = "Memory" }
        );

        var exception = Assert.Throws<InvalidOperationException>(builder.RegisterCoreServices);

        Assert.Contains(
            "Production requires Cache:Mode=Redis",
            exception.Message,
            StringComparison.Ordinal
        );
    }
}
