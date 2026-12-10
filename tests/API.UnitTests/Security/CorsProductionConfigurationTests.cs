using API.Extensions;
using API.Security;
using AstraFlow.Assertions;
using Microsoft.Extensions.Configuration;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying that production CORS configuration isolation prevents base configuration
/// array-index merging from leaking development <c>localhost</c> or LAN origins into Production.
/// </summary>
public sealed class CorsProductionConfigurationTests
{
    /// <summary>
    /// Verifies that overlaying a 6-element production CORS array onto a 6-element base array
    /// replaces all indices 0..5 cleanly with zero inherited <c>localhost</c> entries.
    /// </summary>
    [Fact]
    public void ProductionArrayOverlay_ReplacesAllBaseIndices_WithoutInheritingLocalhost()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"scripe-cors-overlay-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var basePath = Path.Combine(directory, "appsettings.json");
        var prodPath = Path.Combine(directory, "appsettings.Production.json");
        var devPath = Path.Combine(directory, "appsettings.Development.json");

        File.WriteAllText(
            basePath,
            """
            {
              "Cors": {
                "AllowedOrigins": [
                  "https://admin.scripe.org",
                  "https://scripe.admin.scripe.org",
                  "https://*.admin.scripe.org",
                  "https://scripe.org",
                  "https://scripe-frontend-amber.vercel.app",
                  "https://scripe-backend-y215.onrender.com"
                ]
              }
            }
            """
        );
        File.WriteAllText(
            prodPath,
            """
            {
              "Cors": {
                "AllowedOrigins": [
                  "https://scripe.org",
                  "https://www.scripe.org",
                  "https://admin.scripe.org",
                  "https://scripe.admin.scripe.org",
                  "https://*.admin.scripe.org",
                  "https://scripe-frontend-amber.vercel.app"
                ]
              }
            }
            """
        );
        File.WriteAllText(
            devPath,
            """
            {
              "Cors": {
                "AllowedOrigins": [
                  "http://localhost:3000",
                  "https://localhost:3000",
                  "http://scripe.localhost:3000",
                  "http://*.localhost:3000"
                ]
              }
            }
            """
        );

        try
        {
            var prodConfig = new ConfigurationBuilder()
                .AddJsonFile(basePath, optional: false, reloadOnChange: false)
                .AddJsonFile(prodPath, optional: false, reloadOnChange: false)
                .Build();
            var prodOrigins = prodConfig
                .GetSection(CorsSettings.SectionName)
                .Get<CorsSettings>()
                ?.AllowedOrigins
                ?? [];

            prodOrigins.Should().HaveCount(6);
            CorsOriginValidator.IsAllowed("https://localhost:3000", prodOrigins).Should().BeFalse();
            CorsOriginValidator.IsAllowed("http://localhost:3000", prodOrigins).Should().BeFalse();
            CorsOriginValidator
                .IsAllowed("https://admin.scripe.org", prodOrigins)
                .Should()
                .BeTrue();

            var devConfig = new ConfigurationBuilder()
                .AddJsonFile(basePath, optional: false, reloadOnChange: false)
                .AddJsonFile(devPath, optional: false, reloadOnChange: false)
                .Build();
            var devOrigins = devConfig
                .GetSection(CorsSettings.SectionName)
                .Get<CorsSettings>()
                ?.AllowedOrigins
                ?? [];

            CorsOriginValidator
                .IsDevelopmentOriginAllowed("http://localhost:3000", devOrigins)
                .Should()
                .BeTrue();
            CorsOriginValidator
                .IsDevelopmentOriginAllowed("http://scripe.localhost:3000", devOrigins)
                .Should()
                .BeTrue();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies that loading the host <c>appsettings.json</c> overlaid by <c>appsettings.Production.json</c>
    /// never exposes <c>localhost</c> or LAN origins in <see cref="CorsSettings.AllowedOrigins"/> and never
    /// ships a non-empty <c>Security:InternalApiKey</c>.
    /// </summary>
    [Fact]
    public void HostProductionConfiguration_ExcludesLocalhostAndLanOrigins_AndScrubsInternalApiKey()
    {
        var apiDir = FindHostApiDirectory();
        if (apiDir is null)
            return;

        var basePath = Path.Combine(apiDir, "appsettings.json");
        var prodPath = Path.Combine(apiDir, "appsettings.Production.json");
        var devPath = Path.Combine(apiDir, "appsettings.Development.json");

        if (!File.Exists(basePath) || !File.Exists(prodPath))
            return;

        var prodConfig = new ConfigurationBuilder()
            .AddJsonFile(basePath, optional: false, reloadOnChange: false)
            .AddJsonFile(prodPath, optional: false, reloadOnChange: false)
            .Build();

        var prodCors = prodConfig.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
            ?? new CorsSettings();

        prodCors.AllowedOrigins.Should().NotBeNullOrEmpty();
        prodCors
            .AllowedOrigins!.Should()
            .NotContain(origin =>
                origin.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                || origin.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || origin.Contains("192.168.", StringComparison.OrdinalIgnoreCase)
            );

        CorsOriginValidator
            .IsAllowed("https://localhost:3000", prodCors.AllowedOrigins)
            .Should()
            .BeFalse();
        CorsOriginValidator
            .IsAllowed("http://localhost:3000", prodCors.AllowedOrigins)
            .Should()
            .BeFalse();
        CorsOriginValidator
            .IsAllowed("http://192.168.1.33:3000", prodCors.AllowedOrigins)
            .Should()
            .BeFalse();
        CorsOriginValidator
            .IsAllowed("https://admin.scripe.org", prodCors.AllowedOrigins)
            .Should()
            .BeTrue();
        CorsOriginValidator
            .IsAllowed("https://scripe.admin.scripe.org", prodCors.AllowedOrigins)
            .Should()
            .BeTrue();

        string.IsNullOrWhiteSpace(prodConfig["Security:InternalApiKey"]).Should().BeTrue();

        var baseConfig = new ConfigurationBuilder()
            .AddJsonFile(basePath, optional: false, reloadOnChange: false)
            .Build();
        string.IsNullOrWhiteSpace(baseConfig["Security:InternalApiKey"]).Should().BeTrue();

        if (File.Exists(devPath))
        {
            var devConfig = new ConfigurationBuilder()
                .AddJsonFile(basePath, optional: false, reloadOnChange: false)
                .AddJsonFile(devPath, optional: false, reloadOnChange: false)
                .Build();

            var devCors = devConfig.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
                ?? new CorsSettings();

            CorsOriginValidator
                .IsDevelopmentOriginAllowed("http://localhost:3000", devCors.AllowedOrigins)
                .Should()
                .BeTrue();
            CorsOriginValidator
                .IsDevelopmentOriginAllowed("http://scripe.localhost:3000", devCors.AllowedOrigins)
                .Should()
                .BeTrue();
        }
    }

    [Fact]
    public void Testing_cors_validator_allows_https_loopback_only_when_explicitly_allowed_and_rejects_http_or_lookalike()
    {
        var testingOrigins = new[] { "https://localhost:3000" };

        CorsOriginValidator.IsAllowed("https://localhost:3000", testingOrigins).Should().BeTrue();
        CorsOriginValidator
            .IsAllowed("http://localhost:3000", ["http://localhost:3000"])
            .Should()
            .BeFalse();
        CorsOriginValidator
            .IsAllowed("https://localhost.attacker.example", testingOrigins)
            .Should()
            .BeFalse();
    }

    private static string? FindHostApiDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Host", "API");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        return null;
    }
}
