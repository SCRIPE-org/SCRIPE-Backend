using Identity.Infrastructure.Migrations.PostgreSql;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Checks the actual PostgreSQL migration operations without opening a connection.
/// Both directions must preserve existing principals and their dependent rows.
/// </summary>
public sealed class CustomerAccountMigrationTests
{
    private static readonly string[] Dependents =
    [
        "device_registrations",
        "external_logins",
        "otp_codes",
        "refresh_tokens",
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomerNamespaceMovesInPlace(bool reverse)
    {
        var operations = GetOperations(reverse);
        var source = reverse ? "customer_accounts" : "users";
        var target = reverse ? "users" : "customer_accounts";
        var oldId = reverse ? "customer_account_id" : "user_id";
        var newId = reverse ? "user_id" : "customer_account_id";

        // Excludes data rewrites, table recreation, column drops and key replacement.
        Assert.All(operations, operation =>
            Assert.True(
                operation
                    is RenameTableOperation
                        or RenameColumnOperation
                        or RenameIndexOperation
                        or SqlOperation,
                operation.GetType().Name
            )
        );

        var table = Assert.Single(operations.OfType<RenameTableOperation>());
        Assert.Equal("identity", table.Schema);
        Assert.Equal("identity", table.NewSchema ?? table.Schema);
        Assert.Equal(source, table.Name);
        Assert.Equal(target, table.NewName);

        var columns = operations.OfType<RenameColumnOperation>().ToDictionary(c => c.Table);
        Assert.Equal(Dependents.Length + 1, columns.Count);
        foreach (var dependent in Dependents)
        {
            var column = columns[dependent];
            Assert.Equal("identity", column.Schema);
            Assert.Equal(oldId, column.Name);
            Assert.Equal(newId, column.NewName);
        }

        var flag = columns["identity_providers"];
        Assert.Equal("identity", flag.Schema);
        Assert.Equal($"enabled_for_{source}", flag.Name);
        Assert.Equal($"enabled_for_{target}", flag.NewName);

        var indexes = operations.OfType<RenameIndexOperation>().ToDictionary(i => i.Name);
        Assert.Equal(11, indexes.Count);
        foreach (var dependent in Dependents)
            Assert.Equal($"IX_{dependent}_{newId}", indexes[$"IX_{dependent}_{oldId}"].NewName);
        foreach (
            var suffix in new[]
            {
                "email",
                "is_deleted",
                "phone_number",
                "tenant_id",
                "tenant_id_is_active_is_deleted",
                "username",
            }
        )
            Assert.Equal($"IX_{target}_{suffix}", indexes[$"IX_{source}_{suffix}"].NewName);
        Assert.Equal(
            $"IX_identity_providers_enabled_for_{target}",
            indexes[$"IX_identity_providers_enabled_for_{source}"].NewName
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelationshipsRetainIdentityTenantAndDeletionSemantics(bool reverse)
    {
        var operations = GetOperations(reverse);
        var target = reverse ? "users" : "customer_accounts";
        var id = reverse ? "user_id" : "customer_account_id";
        var source = reverse ? "customer_accounts" : "users";
        var oldId = reverse ? "customer_account_id" : "user_id";

        var expected = new List<string>
        {
            $"""ALTER TABLE identity."{target}" RENAME CONSTRAINT "PK_{source}" TO "PK_{target}";""",
            $"""ALTER TABLE identity."{target}" RENAME CONSTRAINT "FK_{source}_tenants_tenant_id" TO "FK_{target}_tenants_tenant_id";""",
        };
        foreach (var dependent in Dependents)
            expected.Add(
                $"""ALTER TABLE identity."{dependent}" RENAME CONSTRAINT "FK_{dependent}_{source}_{oldId}" TO "FK_{dependent}_{target}_{id}";"""
            );

        var sql = operations.OfType<SqlOperation>().ToArray();
        Assert.All(sql, statement => Assert.False(statement.SuppressTransaction));
        Assert.Equal(
            expected,
            sql.SelectMany(statement =>
                statement.Sql.Split(
                    '\n',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
        );
    }

    [Theory]
    [InlineData(false, "users", "customer-accounts", "Identity.Users", "Identity.CustomerAccounts")]
    [InlineData(true, "customer-accounts", "users", "Identity.CustomerAccounts", "Identity.Users")]
    public void GrantsAreMovedInPlaceAndRefuseCollisions(
        bool reverse,
        string source,
        string target,
        string oldFeature,
        string newFeature
    )
    {
        var migration = new PreserveCustomerAccountGrants { ActiveProvider = Provider };
        var operations = reverse ? migration.DownOperations : migration.UpOperations;
        var statement = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(statement.SuppressTransaction);
        var sql = statement.Sql;
        Assert.Contains($"src constant text := '{source}'", sql);
        Assert.Contains($"dst constant text := '{target}'", sql);
        Assert.Contains($"WHEN '{oldFeature}.Enabled' THEN '{newFeature}.Enabled'", sql);
        Assert.Contains("row_security_active", sql);
        Assert.Contains("normalized = dst", sql);
        Assert.Contains("lower(regexp_replace(resource, '[[:space:]]', '', 'g'))", sql);
        Assert.Contains("IN (prefix || src, prefix || dst)", sql);
        Assert.Contains("lower(regexp_replace(field.value", sql);
        Assert.Contains("lower(regexp_replace(code", sql);
        Assert.Contains("string_agg(to_jsonb(mapped_code)::text, ',' ORDER BY pos)", sql);
        Assert.Contains("Updated customer scopes exceed 2000 characters", sql);
        Assert.DoesNotContain("jsonb_agg(", sql);
        Assert.True(
            sql.IndexOf("exceed 2000 characters", StringComparison.Ordinal)
                < sql.IndexOf("UPDATE identity.", StringComparison.Ordinal)
        );
        Assert.Contains("RAISE EXCEPTION", sql);
        Assert.Contains("UPDATE identity.user_group_restrictions", sql);
        Assert.Contains("UPDATE identity.menu_items", sql);
        Assert.Contains("UPDATE identity.roles SET default_landing_target", sql);
        Assert.Contains("UPDATE identity.admin_preferences", sql);
        Assert.Contains("UPDATE identity.personal_access_tokens", sql);
        Assert.Contains("UPDATE identity.admin_delegations", sql);
        Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT INTO", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE identity.role_permissions", sql);
        Assert.DoesNotContain("UPDATE identity.audit_logs", sql);
    }

    private const string Provider = "Npgsql.EntityFrameworkCore.PostgreSQL";

    private static IReadOnlyList<MigrationOperation> GetOperations(bool reverse)
    {
        var migration = new PreserveCustomerAccountIdentity { ActiveProvider = Provider };
        return reverse ? migration.DownOperations : migration.UpOperations;
    }
}
