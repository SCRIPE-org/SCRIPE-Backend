using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Core.Infrastructure.Database;
using Microsoft.Data.SqlClient;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Shared SQL identifier validation, quoting, deterministic hashing, and privileged connection
/// factory utilities used across PostgreSQL, SQL Server, and Oracle RLS DDL builders.
/// </summary>
internal static class RlsDdlIdentifierHelper
{
    public const string EmptyGuidLiteral = "00000000-0000-0000-0000-000000000000";

    public static readonly string[] DefaultModuleSchemas =
    [
        "core",
        "academy",
        "analytics",
        "catalogpricing",
        "communication",
        "compliance",
        "crm",
        "customfields",
        "datatransfer",
        "entitlements",
        "finance",
        "hrms",
        "identity",
        "integrations",
        "marketplace",
        "media",
        "organizationcore",
        "partykernel",
        "plugins",
        "sportscore",
        "venue",
        "workmanagement",
        "hangfire",
    ];

    public static DbConnection CreatePrivilegedConnection(
        DatabaseProvider provider,
        string connectionString
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => new NpgsqlConnection(connectionString),
            DatabaseProvider.SqlServer => new SqlConnection(connectionString),
            DatabaseProvider.Oracle => new OracleConnection(connectionString),
            _ => throw new NotSupportedException($"Unsupported database provider '{provider}'."),
        };

    public static string ComputeDeterministicHash8(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input.ToUpperInvariant()));
        return Convert.ToHexString(bytes, 0, 4);
    }

    public static string ValidateIdentifier(string identifier, string paramName)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 128)
        {
            throw new ArgumentException(
                $"Invalid SQL identifier '{identifier}' (empty or exceeds 128 characters).",
                paramName
            );
        }

        foreach (var ch in identifier)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '_' || ch == '$'))
            {
                throw new ArgumentException(
                    $"Unsafe character '{ch}' in SQL identifier '{identifier}'.",
                    paramName
                );
            }
        }

        if (char.IsDigit(identifier[0]))
        {
            throw new ArgumentException(
                $"SQL identifier '{identifier}' cannot start with a digit.",
                paramName
            );
        }

        return identifier;
    }

    public static string QuotePg(string identifier) =>
        $"\"{ValidateIdentifier(identifier, nameof(identifier))}\"";

    public static string QuoteSqlServer(string identifier) =>
        $"[{ValidateIdentifier(identifier, nameof(identifier))}]";

    public static string QuoteOracle(string identifier) =>
        $"\"{ValidateIdentifier(identifier, nameof(identifier))}\"";

    public static string EscapeSqlLiteral(string value) =>
        value.Replace("'", "''", StringComparison.Ordinal);

    public static async Task ExecuteStatementsAsync(
        DbConnection connection,
        IReadOnlyList<RlsDdlStatement> statements,
        int commandTimeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        foreach (var stmt in statements)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandType = System.Data.CommandType.Text;
            cmd.CommandText = stmt.Sql;
            cmd.CommandTimeout = Math.Max(commandTimeoutSeconds, 60);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public static string RequireTenantColumn(ResolvedRlsTableSpec table) =>
        table.TenantColumnName
        ?? throw new InvalidOperationException(
            $"Table '{table.Schema}.{table.TableName}' ({table.Spec.EntityClrName}, tier {table.Spec.Tier}) requires a resolved TenantColumnName."
        );
}
