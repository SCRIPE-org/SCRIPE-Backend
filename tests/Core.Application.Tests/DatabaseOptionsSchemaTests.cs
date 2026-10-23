using Core.Infrastructure.Database;

namespace Core.Application.Tests;

public sealed class DatabaseOptionsSchemaTests
{
    [Fact]
    public void Single_database_mode_resolves_module_isolated_schema_by_convention()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "PostgreSql"
        };

        var analyticsSchema = options.GetSchema("Analytics");
        var venueSchema = options.GetSchema("Venue");
        var identitySchema = options.GetSchema("Identity");

        Assert.Equal("analytics", analyticsSchema);
        Assert.Equal("venue", venueSchema);
        Assert.Equal("identity", identitySchema);
    }

    [Fact]
    public void Multi_database_mode_resolves_module_isolated_schema_by_convention()
    {
        var options = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql"
        };

        var schema = options.GetSchema("Compliance");

        Assert.Equal("compliance", schema);
    }

    [Fact]
    public void Explicit_module_schema_override_takes_precedence()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "PostgreSql",
            Modules =
            {
                ["Analytics"] = new ModuleDatabaseOptions
                {
                    Schema = "custom_analytics_schema"
                }
            }
        };

        var schema = options.GetSchema("Analytics");

        Assert.Equal("custom_analytics_schema", schema);
    }

    [Fact]
    public void Oracle_provider_uses_uppercase_schema_convention()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "Oracle"
        };

        var schema = options.GetSchema("Analytics");

        Assert.Equal("ANALYTICS", schema);
    }

    [Fact]
    public void Module_specific_oracle_provider_uses_uppercase_schema_convention()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Provider = "PostgreSql",
            Modules =
            {
                ["SpecialModule"] = new ModuleDatabaseOptions
                {
                    Provider = "Oracle"
                }
            }
        };

        var schema = options.GetSchema("SpecialModule");

        Assert.Equal("SPECIALMODULE", schema);
    }

    [Fact]
    public void Null_or_empty_module_name_falls_back_to_global_schema()
    {
        var options = new DatabaseOptions
        {
            Mode = "Single",
            Schema = "shared_dbo"
        };

        var nullSchema = options.GetSchema(null);
        var emptySchema = options.GetSchema(string.Empty);

        Assert.Equal("shared_dbo", nullSchema);
        Assert.Equal("shared_dbo", emptySchema);
    }
}
