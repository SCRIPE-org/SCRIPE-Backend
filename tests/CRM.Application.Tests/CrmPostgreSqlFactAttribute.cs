using Npgsql;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>Opt in only on a dedicated, pre-provisioned local PostgreSQL test database.</summary>
public sealed class CrmPostgreSqlFactAttribute : FactAttribute
{
    internal const string ConnectionVariable = "SCRIPE_CRM_POSTGRESQL_TEST";

    public CrmPostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to an isolated PostgreSQL test database.";
    }

    internal static string VerifyExistingDatabase(string? configuration)
    {
        var connectionString = RequireTestDatabase(configuration);
        using var connection = new NpgsqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT current_database() = @database
                AND current_user = session_user
                AND current_user = @username
                -- A dedicated scratch owner needs no granted roles. Every indirect grant
                -- starts with an explicit membership, including predefined server roles.
                AND NOT EXISTS (
                    SELECT 1 FROM pg_catalog.pg_auth_members
                    WHERE member = current_user::regrole
                )
                AND NOT EXISTS (
                    SELECT 1 FROM pg_catalog.pg_roles
                    WHERE pg_has_role(current_user, oid, 'MEMBER')
                      AND (rolsuper OR rolcreatedb OR rolcreaterole OR rolbypassrls OR rolreplication)
                )
                AND NOT EXISTS (
                    SELECT 1 FROM pg_catalog.pg_database
                    WHERE datname <> current_database() AND datallowconn
                      AND has_database_privilege(current_user, datname, 'CONNECT')
                )
            """;
        var target = new NpgsqlConnectionStringBuilder(connectionString);
        command.Parameters.AddWithValue("database", target.Database!);
        command.Parameters.AddWithValue("username", target.Username!);
        if (command.ExecuteScalar() is not true)
            throw new InvalidOperationException(
                "CRM tests require a dedicated unprivileged role with access only to the scratch database."
            );

        return connectionString;
    }

    internal static string RequireTestDatabase(string? configuration) =>
        RequireTestDatabase(configuration, Environment.GetEnvironmentVariable("PGOPTIONS"));

    internal static string RequireTestDatabase(string? configuration, string? inheritedOptions)
    {
        const string prefix = "scripe_crm_test_";
        if (string.IsNullOrWhiteSpace(configuration))
            throw new InvalidOperationException($"Missing {ConnectionVariable}.");

        var target = new NpgsqlConnectionStringBuilder(configuration);
        if (
            target.Host != "127.0.0.1"
            || target.Port == 5432
            || target.Port <= 0
            || !string.IsNullOrWhiteSpace(inheritedOptions)
            || !string.IsNullOrWhiteSpace(target.SearchPath)
            || !string.IsNullOrWhiteSpace(target.Options)
            || string.IsNullOrWhiteSpace(target.Username)
            || string.Equals(target.Username, "postgres", StringComparison.OrdinalIgnoreCase)
            || target.Database is not { } database
            || !database.StartsWith(prefix, StringComparison.Ordinal)
            || database.Length != prefix.Length + 32
            || !Guid.TryParseExact(database.AsSpan(prefix.Length), "N", out var id)
            || id == Guid.Empty
        )
            throw new InvalidOperationException(
                $"Use {ConnectionVariable} with 127.0.0.1, a non-default port, a dedicated role and a scripe_crm_test_<32 hex digits> database."
            );

        return target.ConnectionString;
    }
}
