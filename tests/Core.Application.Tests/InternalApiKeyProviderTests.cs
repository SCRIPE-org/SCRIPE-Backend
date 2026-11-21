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

    [Theory]
    [InlineData("Production", "")]
    [InlineData("Production", "   ")]
    [InlineData("Production", InternalApiKeyProvider.DevelopmentDefault)]
    [InlineData("Production", "SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment")]
    [InlineData("Production", "change-this-internal-api-key-placeholder-min-32-chars")]
    [InlineData("Production", "REPLACE_WITH_YOUR_LONG_RANDOM_SECRET_32_CHARS_MINIMUM")]
    [InlineData("Staging", "SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment")]
    [InlineData(null, InternalApiKeyProvider.DevelopmentDefault)]
    public void NonDevelopmentRejectsBlankDevAndPlaceholderKeys(string? env, string key) =>
        FluentActions
            .Invoking(() => WithEnv(env, () => InternalApiKeyProvider.Resolve(Config(key))))
            .Should()
            .Throw<InvalidOperationException>();

    [Fact]
    public void NonDevelopmentRejectsKeyConfiguredInProductionAppSettingsFileEvenWhenOverridden()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-internal-key-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(
            path,
            """{"Security":{"InternalApiKey":"SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment"}}"""
        );

        try
        {
            var config = new ConfigurationBuilder()
                .AddJsonFile(path, optional: false, reloadOnChange: false)
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Security:InternalApiKey"] = "env-override-unique-secret-key-at-least-32-chars",
                    }
                )
                .Build();

            FluentActions
                .Invoking(() => WithEnv("Production", () => InternalApiKeyProvider.Resolve(config)))
                .Should()
                .Throw<InvalidOperationException>();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void NonDevelopmentAcceptsEmptyKeyInProductionAppSettingsFileWhenOverridden()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"scripe-internal-key-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "appsettings.Production.json");
        File.WriteAllText(path, """{"Security":{"InternalApiKey":""}}""");

        try
        {
            var config = new ConfigurationBuilder()
                .AddJsonFile(path, optional: false, reloadOnChange: false)
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Security:InternalApiKey"] = "env-override-unique-secret-key-at-least-32-chars",
                    }
                )
                .Build();

            WithEnv("Production", () => InternalApiKeyProvider.Resolve(config))
                .Should()
                .Be("env-override-unique-secret-key-at-least-32-chars");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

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
