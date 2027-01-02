using AstraFlow.Assertions;
using Core.Infrastructure.Database;

namespace Core.Application.Tests;

public sealed class DatabaseOptionsTests
{
    [Theory]
    [InlineData("Data Source=local;Initial Catalog=scripe;User ID=app", DatabaseProvider.SqlServer)]
    [InlineData("data SOURCE = local ; DATABASE = scripe ;user id=app", DatabaseProvider.SqlServer)]
    [InlineData(
        "Data Source=local;User Id=app;TrustServerCertificate=True",
        DatabaseProvider.SqlServer
    )]
    [InlineData(
        "Data Source=local;User Id=app;Integrated Security=True",
        DatabaseProvider.SqlServer
    )]
    [InlineData("Server=local;Application Name='Host=foo;Port=5432'", DatabaseProvider.SqlServer)]
    [InlineData("Data Source=local:1521/xe;User Id=app", DatabaseProvider.Oracle)]
    [InlineData("Data Source=local;User Id=app;Pooling=True", DatabaseProvider.Oracle)]
    [InlineData("HOST = local;Database=scripe;User Id=app", DatabaseProvider.PostgreSql)]
    [InlineData("Server=local;Port=5432;Database=scripe", DatabaseProvider.PostgreSql)]
    public void Auto_provider_uses_connection_keys(string connection, DatabaseProvider expected)
    {
        var options = new DatabaseOptions { ConnectionString = connection };
        options.GetProvider().Should().Be(expected);
        options.GetModuleProvider("Venue").Should().Be(expected);
    }

    [Fact]
    public void Single_database_mode_ignores_module_provider_override_and_returns_shared_provider()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "SqlServer",
            Modules =
            {
                ["SpecialModule"] = new ModuleDatabaseOptions
                {
                    Provider = "Oracle",
                    ConnectionString = "Data Source=oracle.local/xe;",
                },
            },
        };

        var moduleProvider = options.GetModuleProvider("SpecialModule");
        var unknownModuleProvider = options.GetModuleProvider("Identity");
        var resolvedSchema = options.GetSchema("SpecialModule");

        moduleProvider.Should().Be(DatabaseProvider.SqlServer);
        unknownModuleProvider.Should().Be(DatabaseProvider.SqlServer);
        resolvedSchema.Should().Be("specialmodule");
    }

    [Fact]
    public void Single_database_mode_with_auto_provider_detects_from_shared_connection_string()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "Auto",
            ConnectionString = "Host=localhost;Port=5432;Database=scripe;Username=postgres;",
            Modules =
            {
                ["Venue"] = new ModuleDatabaseOptions
                {
                    Provider = "Oracle",
                    ConnectionString = "Server=localhost;Database=Venue;Trusted_Connection=True;",
                },
            },
        };

        var moduleProvider = options.GetModuleProvider("Venue");

        moduleProvider.Should().Be(DatabaseProvider.PostgreSql);
    }

    [Fact]
    public void Multi_database_mode_respects_module_provider_override_and_falls_back_to_shared_provider()
    {
        var options = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            Modules =
            {
                ["Identity"] = new ModuleDatabaseOptions { Provider = "Oracle" },
                ["CRM"] = new ModuleDatabaseOptions { Provider = "SqlServer" },
            },
        };

        options.GetModuleProvider("Identity").Should().Be(DatabaseProvider.Oracle);
        options.GetModuleProvider("CRM").Should().Be(DatabaseProvider.SqlServer);
        options.GetModuleProvider("Venue").Should().Be(DatabaseProvider.PostgreSql);
        options.GetModuleProvider(null).Should().Be(DatabaseProvider.PostgreSql);
        options.GetModuleProvider(string.Empty).Should().Be(DatabaseProvider.PostgreSql);
    }
}
