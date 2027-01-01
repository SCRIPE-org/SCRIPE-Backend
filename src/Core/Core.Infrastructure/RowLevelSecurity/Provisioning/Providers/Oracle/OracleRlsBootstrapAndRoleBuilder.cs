namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Oracle;

/// <summary>
/// Builds idempotent Oracle VPD bootstrap DDL (<c>SCRIPE_RLS_CTX</c>, <c>SCRIPE_RLS_PKG</c>,
/// <c>PUBLIC SYNONYM</c>) and local-development least-privilege user provisioning statements.
/// </summary>
internal static class OracleRlsBootstrapAndRoleBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements() =>
        [
            new(
                Category: "Bootstrap",
                TargetObject: "SCRIPE_RLS_CTX",
                Description: "Create Oracle application context SCRIPE_RLS_CTX bound to SCRIPE_RLS_PKG",
                Sql: "CREATE OR REPLACE CONTEXT SCRIPE_RLS_CTX USING SCRIPE_RLS_PKG"
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "SCRIPE_RLS_PKG (SPEC)",
                Description: "Create Oracle RLS context package specification (matches RlsProviderSqlAdapter.OracleApplySql)",
                Sql: """
                CREATE OR REPLACE PACKAGE SCRIPE_RLS_PKG AS
                    PROCEDURE SET_CONTEXT(
                        p_tid_hex   IN VARCHAR2,
                        p_htid_hex  IN VARCHAR2,
                        p_atids_hex IN VARCHAR2,
                        p_plat      IN VARCHAR2,
                        p_bypass    IN VARCHAR2
                    );
                    PROCEDURE CLEAR_CONTEXT;
                    FUNCTION IS_BYPASS RETURN BOOLEAN;
                    FUNCTION IS_PLATFORM_SCOPE RETURN BOOLEAN;
                END SCRIPE_RLS_PKG;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "SCRIPE_RLS_PKG (BODY)",
                Description: "Create Oracle RLS context package body using DBMS_SESSION.SET_CONTEXT / CLEAR_CONTEXT",
                Sql: """
                CREATE OR REPLACE PACKAGE BODY SCRIPE_RLS_PKG AS
                    PROCEDURE SET_CONTEXT(
                        p_tid_hex   IN VARCHAR2,
                        p_htid_hex  IN VARCHAR2,
                        p_atids_hex IN VARCHAR2,
                        p_plat      IN VARCHAR2,
                        p_bypass    IN VARCHAR2
                    ) IS
                    BEGIN
                        DBMS_SESSION.SET_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX', p_tid_hex);
                        DBMS_SESSION.SET_CONTEXT('SCRIPE_RLS_CTX', 'HOME_TENANT_ID_HEX', p_htid_hex);
                        DBMS_SESSION.SET_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX', p_atids_hex);
                        DBMS_SESSION.SET_CONTEXT('SCRIPE_RLS_CTX', 'IS_PLATFORM_SCOPE', NVL(p_plat, 'false'));
                        DBMS_SESSION.SET_CONTEXT('SCRIPE_RLS_CTX', 'RLS_BYPASS', NVL(p_bypass, 'false'));
                    END SET_CONTEXT;

                    PROCEDURE CLEAR_CONTEXT IS
                    BEGIN
                        DBMS_SESSION.CLEAR_ALL_CONTEXT('SCRIPE_RLS_CTX');
                    END CLEAR_CONTEXT;

                    FUNCTION IS_BYPASS RETURN BOOLEAN IS
                    BEGIN
                        RETURN NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'RLS_BYPASS'), 'false') = 'true';
                    END IS_BYPASS;

                    FUNCTION IS_PLATFORM_SCOPE RETURN BOOLEAN IS
                    BEGIN
                        RETURN NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'IS_PLATFORM_SCOPE'), 'false') = 'true';
                    END IS_PLATFORM_SCOPE;
                END SCRIPE_RLS_PKG;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "PUBLIC SYNONYM SCRIPE_RLS_PKG",
                Description: "Create public synonym for SCRIPE_RLS_PKG so least-privilege SCRIPE_APP sessions resolve SET_CONTEXT/CLEAR_CONTEXT",
                Sql: """
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE OR REPLACE PUBLIC SYNONYM SCRIPE_RLS_PKG FOR "' || USER || '"."SCRIPE_RLS_PKG"';
                END;
                """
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
        var appUser = appRoleName.ToUpperInvariant();
        var migratorUser = migratorRoleName.ToUpperInvariant();
        var effectiveAppPwd = ValidateOraclePasswordLiteral(
            string.IsNullOrWhiteSpace(appRolePassword) ? "ScripeDev_RlsApp_2026!" : appRolePassword,
            nameof(appRolePassword)
        );
        var effectiveMigratorPwd = ValidateOraclePasswordLiteral(
            string.IsNullOrWhiteSpace(migratorRolePassword)
                ? "ScripeDev_Migrator_2026!"
                : migratorRolePassword,
            nameof(migratorRolePassword)
        );

        var oracleSchemasLit = string.Join(
            ", ",
            RlsDdlIdentifierHelper.DefaultModuleSchemas.Select(s =>
                $"'{RlsDdlIdentifierHelper.EscapeSqlLiteral(s.ToUpperInvariant())}'"
            )
        );

        var ensureAppUserSql = grantsOnly
            ? $"""
                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{appUser}';
                IF v_cnt = 0 THEN
                    RAISE_APPLICATION_ERROR(-20901, 'Runtime user "{appUser}" does not exist. Re-run without --grants-only using a privileged connection.');
                END IF;
                """
            : $"""
                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{appUser}';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'CREATE USER "{appUser}" IDENTIFIED BY "{effectiveAppPwd}"';
                END IF;
                """;

        var ensureMigratorUserSql = grantsOnly
            ? $"""
                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{migratorUser}';
                IF v_cnt = 0 THEN
                    RAISE_APPLICATION_ERROR(-20901, 'Migrator user "{migratorUser}" does not exist. Re-run without --grants-only using a privileged connection.');
                END IF;
                """
            : $"""
                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{migratorUser}';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'CREATE USER "{migratorUser}" IDENTIFIED BY "{effectiveMigratorPwd}"';
                END IF;
                """;

        var sql = $"""
            DECLARE
                v_cnt NUMBER;
            BEGIN
                {ensureAppUserSql}
                EXECUTE IMMEDIATE 'GRANT CREATE SESSION TO "{appUser}"';
                EXECUTE IMMEDIATE 'GRANT EXECUTE ON SCRIPE_RLS_PKG TO "{appUser}"';
                BEGIN
                    EXECUTE IMMEDIATE 'CREATE OR REPLACE PUBLIC SYNONYM SCRIPE_RLS_PKG FOR "' || USER || '"."SCRIPE_RLS_PKG"';
                EXCEPTION
                    WHEN OTHERS THEN
                        EXECUTE IMMEDIATE 'CREATE OR REPLACE SYNONYM "{appUser}"."SCRIPE_RLS_PKG" FOR "' || USER || '"."SCRIPE_RLS_PKG"';
                END;
                BEGIN
                    EXECUTE IMMEDIATE 'REVOKE EXEMPT ACCESS POLICY FROM "{appUser}"';
                EXCEPTION
                    WHEN OTHERS THEN NULL;
                END;

                -- Grant least-privilege DML on all SCRIPE module tables and SELECT on sequences to runtime role (excluding __EFMigrationsHistory).
                FOR r_tbl IN (
                    SELECT OWNER, TABLE_NAME
                    FROM ALL_TABLES
                    WHERE (OWNER IN ({oracleSchemasLit}) OR OWNER = USER)
                      AND UPPER(TABLE_NAME) <> '__EFMIGRATIONSHISTORY'
                ) LOOP
                    EXECUTE IMMEDIATE 'GRANT SELECT, INSERT, UPDATE, DELETE ON "' || r_tbl.OWNER || '"."' || r_tbl.TABLE_NAME || '" TO "{appUser}"';
                END LOOP;

                FOR r_seq IN (
                    SELECT SEQUENCE_OWNER, SEQUENCE_NAME
                    FROM ALL_SEQUENCES
                    WHERE SEQUENCE_OWNER IN ({oracleSchemasLit}) OR SEQUENCE_OWNER = USER
                ) LOOP
                    EXECUTE IMMEDIATE 'GRANT SELECT ON "' || r_seq.SEQUENCE_OWNER || '"."' || r_seq.SEQUENCE_NAME || '" TO "{appUser}"';
                END LOOP;

                {ensureMigratorUserSql}
                EXECUTE IMMEDIATE 'GRANT CREATE SESSION, CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE ANY CONTEXT, CREATE PUBLIC SYNONYM TO "{migratorUser}"';
                EXECUTE IMMEDIATE 'GRANT EXECUTE ON DBMS_RLS TO "{migratorUser}"';
            END;
            """;

        return
        [
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{migratorUser}, {appUser}",
                Description: grantsOnly
                    ? $"Verify existing Oracle users '{appUser}' and '{migratorUser}' and apply least-privilege DML/package grants"
                    : $"Create least-privilege Oracle user '{appUser}' (DML grants + SCRIPE_RLS_PKG synonym, without EXEMPT ACCESS POLICY) and '{migratorUser}'",
                Sql: sql
            ),
        ];
    }

    private static string ValidateOraclePasswordLiteral(string password, string paramName)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException("Oracle role password cannot be empty.", paramName);
        }

        foreach (var ch in password)
        {
            if (ch is '"' or '\'' or ';' || char.IsControl(ch))
            {
                throw new ArgumentException(
                    "Oracle role password cannot contain double quotes, single quotes, semicolons, or control characters.",
                    paramName
                );
            }
        }

        return password;
    }

    internal static IReadOnlyList<RlsDdlStatement> BuildScopedGrants(string app, string[] schemas)
    {
        var user = app.ToUpperInvariant();
        return schemas
            .Select(schema =>
            {
                var owner = schema.ToUpperInvariant();
                return new RlsDdlStatement(
                    Category: "DevRole",
                    TargetObject: schema,
                    Description: $"Grant runtime DML in {schema} to {user}",
                    Sql: $"""
                    BEGIN
                        EXECUTE IMMEDIATE 'GRANT EXECUTE ON SCRIPE_RLS_PKG TO "{user}"';
                        FOR t IN (SELECT TABLE_NAME FROM ALL_TABLES
                                  WHERE OWNER = '{owner}' AND UPPER(TABLE_NAME) <> '__EFMIGRATIONSHISTORY') LOOP
                            EXECUTE IMMEDIATE 'GRANT SELECT, INSERT, UPDATE, DELETE ON "{owner}".'
                                || DBMS_ASSERT.ENQUOTE_NAME(t.TABLE_NAME, FALSE) || ' TO "{user}"';
                        END LOOP;
                        FOR s IN (SELECT SEQUENCE_NAME FROM ALL_SEQUENCES WHERE SEQUENCE_OWNER = '{owner}') LOOP
                            EXECUTE IMMEDIATE 'GRANT SELECT ON "{owner}".'
                                || DBMS_ASSERT.ENQUOTE_NAME(s.SEQUENCE_NAME, FALSE) || ' TO "{user}"';
                        END LOOP;
                    END;
                    """
                );
            })
            .ToArray();
    }
}
