namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;

/// <summary>
/// Builds idempotent SQL Server RLS bootstrap (<c>[rls]</c> schema) and local-development
/// least-privilege login/user provisioning statements.
/// </summary>
internal static class SqlServerRlsBootstrapAndRoleBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements() =>
        [
            new(
                Category: "Bootstrap",
                TargetObject: "[rls]",
                Description: "Ensure [rls] schema exists for SQL Server SCHEMABINDING inline TVFs and security policies",
                Sql: "IF SCHEMA_ID(N'rls') IS NULL EXEC(N'CREATE SCHEMA [rls];');"
            ),
        ];

    public static IReadOnlyList<RlsDdlStatement> BuildDevRoleSetupSql(
        string appRoleName,
        string migratorRoleName,
        string? appRolePassword,
        string? migratorRolePassword,
        bool grantsOnly = false
    )
    {
        var effectiveAppPwd = RlsDdlIdentifierHelper.EscapeSqlLiteral(
            string.IsNullOrWhiteSpace(appRolePassword) ? "ScripeDev_RlsApp_2026!" : appRolePassword
        );
        var effectiveMigratorPwd = RlsDdlIdentifierHelper.EscapeSqlLiteral(
            string.IsNullOrWhiteSpace(migratorRolePassword)
                ? "ScripeDev_Migrator_2026!"
                : migratorRolePassword
        );
        var qApp = RlsDdlIdentifierHelper.QuoteSqlServer(appRoleName);
        var qMigrator = RlsDdlIdentifierHelper.QuoteSqlServer(migratorRoleName);

        var createLoginsSql = grantsOnly
            ? "-- --grants-only: skipping server-login provisioning; assuming logins already exist."
            : $"""
                IF SUSER_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(appRoleName)}') IS NULL
                    CREATE LOGIN {qApp} WITH PASSWORD = N'{effectiveAppPwd}', CHECK_POLICY = OFF;
                IF SUSER_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(migratorRoleName)}') IS NULL
                    CREATE LOGIN {qMigrator} WITH PASSWORD = N'{effectiveMigratorPwd}', CHECK_POLICY = OFF;
                """;

        var sql = $"""
            {createLoginsSql}

            IF DATABASE_PRINCIPAL_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                appRoleName
            )}') IS NULL
                CREATE USER {qApp} FOR LOGIN {qApp};
            IF DATABASE_PRINCIPAL_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                migratorRoleName
            )}') IS NULL
                CREATE USER {qMigrator} FOR LOGIN {qMigrator};

            ALTER ROLE [db_datareader] ADD MEMBER {qApp};
            ALTER ROLE [db_datawriter] ADD MEMBER {qApp};
            ALTER ROLE [db_owner] ADD MEMBER {qMigrator};

            IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
                DENY SELECT, INSERT, UPDATE, DELETE ON [dbo].[__EFMigrationsHistory] TO {qApp};
            """;

        return
        [
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{migratorRoleName}, {appRoleName}",
                Description: grantsOnly
                    ? $"Verify/grant database-level roles for non-sysadmin '{appRoleName}' (db_datareader/db_datawriter) and '{migratorRoleName}' (db_owner)"
                    : $"Create non-sysadmin '{appRoleName}' (db_datareader/db_datawriter) and '{migratorRoleName}' (db_owner) SQL Server logins/users",
                Sql: sql
            ),
        ];
    }

    internal static IReadOnlyList<RlsDdlStatement> BuildScopedGrants(string app, string[] schemas)
    {
        var user = RlsDdlIdentifierHelper.QuoteSqlServer(app);
        return schemas
            .Select(schema =>
            {
                var name = RlsDdlIdentifierHelper.QuoteSqlServer(schema);
                return new RlsDdlStatement(
                    Category: "DevRole",
                    TargetObject: schema,
                    Description: $"Grant runtime DML in {schema} to {app}",
                    Sql: $"""
                    GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::{name} TO {user};
                    IF OBJECT_ID(N'{name}.[__EFMigrationsHistory]', N'U') IS NOT NULL
                        DENY SELECT, INSERT, UPDATE, DELETE ON {name}.[__EFMigrationsHistory] TO {user};
                    """
                );
            })
            .ToArray();
    }
}
