using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Move the existing customer relation and its dependents in place. Keeping
/// relation identities preserves tenant policies, grants and nullable FK rows.
/// </summary>
public partial class PreserveCustomerAccountIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Rename(migrationBuilder, "users", "customer_accounts", "user_id", "customer_account_id");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Rename(migrationBuilder, "customer_accounts", "users", "customer_account_id", "user_id");

    private static void Rename(
        MigrationBuilder migrationBuilder,
        string source,
        string target,
        string oldId,
        string newId
    )
    {
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new NotSupportedException("Customer account rename requires PostgreSQL.");

        migrationBuilder.RenameTable(name: source, schema: "identity", newName: target);

        // EF has no RenameConstraint operation. A constraint rename also
        // renames its backing index without rebuilding it or dropping an FK.
        migrationBuilder.Sql(
            $"""
            ALTER TABLE identity."{target}" RENAME CONSTRAINT "PK_{source}" TO "PK_{target}";
            ALTER TABLE identity."{target}" RENAME CONSTRAINT "FK_{source}_tenants_tenant_id" TO "FK_{target}_tenants_tenant_id";
            """
        );

        string[] indexes =
        [
            "email",
            "is_deleted",
            "phone_number",
            "tenant_id",
            "tenant_id_is_active_is_deleted",
            "username",
        ];
        foreach (var suffix in indexes)
            migrationBuilder.RenameIndex(
                name: $"IX_{source}_{suffix}",
                schema: "identity",
                table: target,
                newName: $"IX_{target}_{suffix}"
            );

        string[] dependents =
        [
            "device_registrations",
            "external_logins",
            "otp_codes",
            "refresh_tokens",
        ];
        foreach (var table in dependents)
        {
            RenameIndexedColumn(table, oldId, newId);
            migrationBuilder.Sql(
                $"""
                ALTER TABLE identity."{table}" RENAME CONSTRAINT "FK_{table}_{source}_{oldId}" TO "FK_{table}_{target}_{newId}";
                """
            );
        }

        RenameIndexedColumn("identity_providers", $"enabled_for_{source}", $"enabled_for_{target}");

        void RenameIndexedColumn(string table, string from, string to)
        {
            migrationBuilder.RenameColumn(
                name: from,
                schema: "identity",
                table: table,
                newName: to
            );
            migrationBuilder.RenameIndex(
                name: $"IX_{table}_{from}",
                schema: "identity",
                table: table,
                newName: $"IX_{table}_{to}"
            );
        }
    }
}
