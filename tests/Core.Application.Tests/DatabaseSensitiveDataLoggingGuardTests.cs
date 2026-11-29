using AstraFlow.Assertions;
using Core.Infrastructure.Database;

namespace Core.Application.Tests;

/// <summary>
/// Collection that serialises tests mutating process-wide environment variables.
/// </summary>
[CollectionDefinition(nameof(EnvironmentVariableCollection), DisableParallelization = true)]
public sealed class EnvironmentVariableCollection;

/// <summary>
/// Proves the production guard around EF Core sensitive-data logging: it is off by default,
/// honoured outside Production, and ignored in Production unless explicitly overridden.
/// </summary>
[Collection(nameof(EnvironmentVariableCollection))]
public sealed class DatabaseSensitiveDataLoggingGuardTests
{
    private static bool Evaluate(string? environment, Action<DatabaseOptions> configure)
    {
        var prevAspNet = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var prevDotNet = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", environment);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);
            var options = new DatabaseOptions();
            configure(options);
            return options.IsSensitiveDataLoggingEffective;
        }
        finally
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", prevAspNet);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", prevDotNet);
        }
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    [InlineData(null)]
    public void DefaultsToDisabledInEveryEnvironment(string? env) =>
        Evaluate(env, _ => { }).Should().BeFalse();

    [Fact]
    public void EnabledInDevelopmentWhenConfigured() =>
        Evaluate("Development", o => o.EnableSensitiveDataLogging = true).Should().BeTrue();

    [Theory]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData(null)] // no environment set => treated as Production (fail closed)
    public void IgnoredInProductionWithoutBreakGlassOverride(string? env) =>
        Evaluate(env, o => o.EnableSensitiveDataLogging = true).Should().BeFalse();

    [Fact]
    public void AllowedInProductionOnlyWithBreakGlassOverride() =>
        Evaluate(
                "Production",
                o =>
                {
                    o.EnableSensitiveDataLogging = true;
                    o.AllowSensitiveDataLoggingInProduction = true;
                }
            )
            .Should()
            .BeTrue();

    [Fact]
    public void OverrideAloneDoesNotEnableLogging() =>
        Evaluate("Production", o => o.AllowSensitiveDataLoggingInProduction = true)
            .Should()
            .BeFalse();
}
