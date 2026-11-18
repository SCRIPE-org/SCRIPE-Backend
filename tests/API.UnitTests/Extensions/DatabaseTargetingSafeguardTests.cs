using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Extensions;

public sealed class DatabaseTargetingSafeguardTests : IDisposable
{
    public DatabaseTargetingSafeguardTests()
    {
        ClearTestFlags();
    }

    public void Dispose()
    {
        ClearTestFlags();
    }

    private static void ClearTestFlags()
    {
        Environment.SetEnvironmentVariable("SCRIPE_TEST_SUITE", null);
        Environment.SetEnvironmentVariable("E2E_SAFEGUARD_MODE", null);
        Environment.SetEnvironmentVariable("SCRIPE_E2E_TEST", null);
        Environment.SetEnvironmentVariable("PLAYWRIGHT_TEST", null);
    }

    private static WebApplicationBuilder CreateBuilder(
        string environmentName,
        string connectionString
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environmentName, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = connectionString,
                ["Database:Provider"] = "PostgreSql",
                ["Database:Mode"] = "Single",
            }
        );
        return builder;
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_InTestingEnvironment_WhenTargetingScripeShared_ThrowsInvalidOperationException()
    {
        var builder = CreateBuilder(
            "Testing",
            "Host=localhost;Port=5432;Database=SCRIPE_SHARED;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*CRITICAL DATABASE TARGETING SAFEGUARD*SCRIPE_SHARED*");
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_WithTestSuiteFlag_WhenTargetingScripeShared_ThrowsInvalidOperationException()
    {
        Environment.SetEnvironmentVariable("SCRIPE_TEST_SUITE", "true");
        var builder = CreateBuilder(
            Environments.Development,
            "Host=localhost;Port=5432;Database=SCRIPE_SHARED;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*CRITICAL DATABASE TARGETING SAFEGUARD*SCRIPE_SHARED*");
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_WithE2ESafeguardFlag_WhenTargetingScripeShared_ThrowsInvalidOperationException()
    {
        Environment.SetEnvironmentVariable("E2E_SAFEGUARD_MODE", "true");
        var builder = CreateBuilder(
            Environments.Development,
            "Host=localhost;Port=5432;Database=SCRIPE_SHARED;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*CRITICAL DATABASE TARGETING SAFEGUARD*SCRIPE_SHARED*");
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_InTestingEnvironment_WhenTargetingUnauthorizedDatabase_ThrowsInvalidOperationException()
    {
        var builder = CreateBuilder(
            "Testing",
            "Host=localhost;Port=5432;Database=ProductionMirrorDb;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("*not recognized as an authorized isolated test database*");
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_InTestingEnvironment_WhenTargetingScripeUat_Succeeds()
    {
        var builder = CreateBuilder(
            "Testing",
            "Host=localhost;Port=5432;Database=SCRIPE_UAT;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateDatabaseTargetingSafeguards_InDevelopment_WithoutTestFlags_Succeeds()
    {
        var builder = CreateBuilder(
            Environments.Development,
            "Host=localhost;Port=5432;Database=SCRIPE_SHARED;Username=postgres;Password=secret;"
        );

        var act = () => builder.ValidateDatabaseTargetingSafeguards();

        act.Should().NotThrow();
    }

    [Fact]
    public void GetActiveDatabaseTarget_ParsesPostgreSqlConnectionString_Correctly()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:ConnectionString"] =
                        "Host=127.0.0.1;Port=5433;Database=SCRIPE_UAT;Username=postgres;Password=secret;",
                    ["Database:Provider"] = "PostgreSql",
                    ["Database:Mode"] = "Single",
                }
            )
            .Build();

        var (database, server, port, provider, mode) = HostConfiguration.GetActiveDatabaseTarget(
            config
        );

        database.Should().Be("SCRIPE_UAT");
        server.Should().Be("127.0.0.1");
        port.Should().Be(5433);
        provider.Should().Be("PostgreSql");
        mode.Should().Be("Single");
    }

    [Fact]
    public void SystemDiagnosticsController_GetDatabaseTarget_ReturnsOkWithExpectedPayload()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:ConnectionString"] =
                        "Host=localhost;Port=5432;Database=SCRIPE_UAT;Username=postgres;Password=1598741258;",
                    ["Database:Provider"] = "PostgreSql",
                    ["Database:Mode"] = "Single",
                }
            )
            .Build();

        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Testing");

        var controller = new SystemDiagnosticsController(config, env);

        var result = controller.GetDatabaseTarget() as OkObjectResult;

        result.Should().NotBeNull();
        result!.StatusCode.Should().Be(200);

        var payload = result.Value as DatabaseTargetDiagnosticResponse;
        payload.Should().NotBeNull();
        payload!.Database.Should().Be("SCRIPE_UAT");
        payload.Server.Should().Be("localhost");
        payload.Port.Should().Be(5432);
        payload.Environment.Should().Be("Testing");
        payload.Provider.Should().Be("PostgreSql");
        payload.Mode.Should().Be("Single");
    }
}
