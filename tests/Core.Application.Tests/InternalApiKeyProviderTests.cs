using AstraFlow.Assertions;
using Core.Infrastructure.Security;
using Microsoft.Extensions.Configuration;

namespace Core.Application.Tests;

/// <summary>
/// Proves the internal HMAC key fails closed outside Development instead of using the public dev constant.
/// </summary>
[Collection(nameof(EnvironmentVariableCollection))]
public sealed class InternalApiKeyProviderTests
{
    private static IConfiguration Config(string? key) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                key is null
                    ? []
                    : new Dictionary<string, string?> { ["Security:InternalApiKey"] = key }
            )
            .Build();

    private static T WithEnv<T>(string? env, Func<T> action)
    {
        var prevA = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var prevD = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", env);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);
            return action();
        }
        finally
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", prevA);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", prevD);
        }
    }

    [Fact]
    public void DevelopmentFallsBackToDefaultWhenUnset() =>
        WithEnv("Development", () => InternalApiKeyProvider.Resolve(Config(null)))
            .Should()
            .Be(InternalApiKeyProvider.DevelopmentDefault);

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData(null)]
    public void NonDevelopmentThrowsWhenUnset(string? env) =>
        FluentActions
            .Invoking(() => WithEnv(env, () => InternalApiKeyProvider.Resolve(Config(null))))
            .Should()
            .Throw<InvalidOperationException>();

    [Fact]
    public void NonDevelopmentRejectsPublicDefaultKey() =>
        FluentActions
            .Invoking(() =>
                WithEnv(
                    "Production",
                    () =>
                        InternalApiKeyProvider.Resolve(
                            Config(InternalApiKeyProvider.DevelopmentDefault)
                        )
                )
            )
            .Should()
            .Throw<InvalidOperationException>();

    [Fact]
    public void ConfiguredUniqueKeyIsReturnedEverywhere()
    {
        WithEnv("Production", () => InternalApiKeyProvider.Resolve(Config("unique-test-key")))
            .Should()
            .Be("unique-test-key");
        WithEnv("Development", () => InternalApiKeyProvider.Resolve(Config("unique-test-key")))
            .Should()
            .Be("unique-test-key");
    }
}
