namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;

/// <summary>
/// Builds idempotent local-development PostgreSQL role and schema-grant provisioning statements
/// for least-privilege <c>scripe_app</c> (<c>rolsuper=false, rolbypassrls=false</c>) and <c>scripe_migrator</c>.
/// </summary>
internal static class PostgresRlsDevRoleBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildDevRoleSetupSql(
        string appRoleName,
        string migratorRoleName,
        string? appRolePassword,
        string? migratorRolePassword,
        bool grantsOnly = false,
        string[]? schemas = null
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
        var safeAppLit = RlsDdlIdentifierHelper.EscapeSqlLiteral(appRoleName);
        var safeMigratorLit = RlsDdlIdentifierHelper.EscapeSqlLiteral(migratorRoleName);

        var schemaArraySql = string.Join(
            ", ",
            (schemas ?? RlsDdlIdentifierHelper.DefaultModuleSchemas).Select(s =>
                $"'{RlsDdlIdentifierHelper.EscapeSqlLiteral(s)}'"
            )
        );

        var createRolesSql = grantsOnly
            ? $"""
                DO $scripe_dev_roles$
                DECLARE
                    v_app_login boolean := false;
                    v_app_createdb boolean := true;
                    v_app_createrole boolean := true;
                    v_app_super boolean := true;
                    v_app_bypass boolean := true;
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{safeMigratorLit}') THEN
                        RAISE EXCEPTION 'Migrator role % does not exist. Create it first without --grants-only using a superuser Database:MigrationConnectionString.',
                            '{safeMigratorLit}';
                    END IF;

                    IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{safeAppLit}') THEN
                        RAISE EXCEPTION 'Runtime role % does not exist. Create it first without --grants-only using a superuser Database:MigrationConnectionString.',
                            '{safeAppLit}';
                    END IF;

                    -- Post-check: assert runtime role strictly has rolsuper = false AND rolbypassrls = false and least-privilege flags.
                    SELECT r.rolcanlogin, r.rolcreatedb, r.rolcreaterole, r.rolsuper, r.rolbypassrls
                    INTO v_app_login, v_app_createdb, v_app_createrole, v_app_super, v_app_bypass
                    FROM pg_catalog.pg_roles r
                    WHERE r.rolname = '{safeAppLit}';

                    IF v_app_super OR v_app_bypass THEN
                        RAISE EXCEPTION 'SECURITY FATAL: Runtime role % has unsafe privileges (rolsuper=%, rolbypassrls=%).',
                            '{safeAppLit}', v_app_super, v_app_bypass;
                    END IF;

                    IF NOT v_app_login OR v_app_createdb OR v_app_createrole THEN
                        RAISE EXCEPTION 'SECURITY FATAL: Runtime role % does not satisfy least-privilege role flags (login=%, createdb=%, createrole=%). Re-run without --grants-only using a superuser Database:MigrationConnectionString.',
                            '{safeAppLit}', v_app_login, v_app_createdb, v_app_createrole;
                    END IF;
                END
                $scripe_dev_roles$;
                """
            : $"""
                DO $scripe_dev_roles$
                DECLARE
                    v_caller_is_super boolean := false;
                    v_app_login boolean := false;
                    v_app_createdb boolean := true;
                    v_app_createrole boolean := true;
                    v_app_super boolean := true;
                    v_app_bypass boolean := true;
                BEGIN
                    SELECT r.rolsuper INTO v_caller_is_super
                    FROM pg_catalog.pg_roles r
                    WHERE r.rolname = current_user;

                    IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{safeMigratorLit}') THEN
                        EXECUTE pg_catalog.format(
                            'CREATE ROLE %I WITH LOGIN CREATEDB CREATEROLE PASSWORD %L',
                            '{safeMigratorLit}',
                            '{effectiveMigratorPwd}'
                        );
                    END IF;

                    IF v_caller_is_super THEN
                        BEGIN
                            EXECUTE pg_catalog.format('ALTER ROLE %I WITH BYPASSRLS', '{safeMigratorLit}');
                        EXCEPTION
                            WHEN insufficient_privilege THEN
                                RAISE NOTICE 'Skipping BYPASSRLS on % (caller lacks superuser privilege).', '{safeMigratorLit}';
                        END;
                    END IF;

                    -- Omit superuser-restricted role flags so managed PostgreSQL (e.g., Supabase postgres rolsuper=false) succeeds cleanly.
                    IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{safeAppLit}') THEN
                        EXECUTE pg_catalog.format(
                            'CREATE ROLE %I WITH LOGIN NOCREATEDB NOCREATEROLE PASSWORD %L',
                            '{safeAppLit}',
                            '{effectiveAppPwd}'
                        );
                    ELSE
                        SELECT r.rolcanlogin, r.rolcreatedb, r.rolcreaterole
                        INTO v_app_login, v_app_createdb, v_app_createrole
                        FROM pg_catalog.pg_roles r
                        WHERE r.rolname = '{safeAppLit}';

                        IF NOT v_app_login OR v_app_createdb OR v_app_createrole THEN
                            BEGIN
                                EXECUTE pg_catalog.format(
                                    'ALTER ROLE %I WITH LOGIN NOCREATEDB NOCREATEROLE',
                                    '{safeAppLit}'
                                );
                            EXCEPTION
                                WHEN insufficient_privilege THEN
                                    RAISE EXCEPTION 'Role % requires attribute hardening (login=%, createdb=%, createrole=%) but caller % lacks privilege to ALTER ROLE. Re-run with a superuser Database:MigrationConnectionString or have a DBA harden the role.',
                                        '{safeAppLit}', v_app_login, v_app_createdb, v_app_createrole, current_user;
                            END;
                        END IF;
                    END IF;

                    -- Post-check: assert runtime role strictly has rolsuper = false AND rolbypassrls = false.
                    SELECT r.rolsuper, r.rolbypassrls
                    INTO v_app_super, v_app_bypass
                    FROM pg_catalog.pg_roles r
                    WHERE r.rolname = '{safeAppLit}';

                    IF v_app_super OR v_app_bypass THEN
                        RAISE EXCEPTION 'SECURITY FATAL: Runtime role % has unsafe privileges (rolsuper=%, rolbypassrls=%).',
                            '{safeAppLit}', v_app_super, v_app_bypass;
                    END IF;
                END
                $scripe_dev_roles$;
                """;

        var createSchemasSql = grantsOnly
            ? string.Empty
            : $"""
                IF v_can_set_migrator_defaults THEN
                    EXECUTE pg_catalog.format('CREATE SCHEMA IF NOT EXISTS %I AUTHORIZATION %I', v_schema, '{safeMigratorLit}');
                ELSE
                    EXECUTE pg_catalog.format('CREATE SCHEMA IF NOT EXISTS %I', v_schema);
                END IF;

                IF v_caller_is_super THEN
                    EXECUTE pg_catalog.format('ALTER SCHEMA %I OWNER TO %I', v_schema, '{safeMigratorLit}');
                    FOR v_obj IN
                        SELECT c.relname, c.relkind
                        FROM pg_catalog.pg_class c
                        INNER JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                        WHERE n.nspname = v_schema
                          AND c.relkind IN ('r', 'p', 'S')
                          -- Skip sequences bound to a table column (SERIAL 'a' / IDENTITY 'i');
                          -- PostgreSQL raises 0A000 on ALTER SEQUENCE OWNER TO and transfers them with their table.
                          AND NOT (
                              c.relkind = 'S'
                              AND EXISTS (
                                  SELECT 1
                                  FROM pg_catalog.pg_depend d
                                  WHERE d.classid = 'pg_catalog.pg_class'::regclass
                                    AND d.refclassid = 'pg_catalog.pg_class'::regclass
                                    AND d.objid = c.oid
                                    AND d.deptype IN ('a', 'i')
                              )
                          )
                        ORDER BY CASE WHEN c.relkind = 'S' THEN 1 ELSE 0 END, c.relname
                    LOOP
                        IF v_obj.relkind = 'S' THEN
                            EXECUTE pg_catalog.format('ALTER SEQUENCE %I.%I OWNER TO %I', v_schema, v_obj.relname, '{safeMigratorLit}');
                        ELSE
                            EXECUTE pg_catalog.format('ALTER TABLE %I.%I OWNER TO %I', v_schema, v_obj.relname, '{safeMigratorLit}');
                        END IF;
                    END LOOP;
                END IF;
                """;
        var databasePrivilegesSql = schemas is not null
            ? string.Empty
            : $"""
                    EXECUTE pg_catalog.format('GRANT CONNECT, CREATE ON DATABASE %I TO %I', v_db, '{safeMigratorLit}');
                    EXECUTE pg_catalog.format('GRANT CONNECT ON DATABASE %I TO %I', v_db, '{safeAppLit}');
                    EXECUTE pg_catalog.format('GRANT ALL ON SCHEMA public TO %I', '{safeMigratorLit}');
                    -- Do NOT grant USAGE on public to runtime role; revoke CREATE on public explicitly.
                    EXECUTE pg_catalog.format('REVOKE CREATE ON SCHEMA public FROM %I', '{safeAppLit}');
                """;
        var sharedPrivilegesSql = schemas is not null
            ? string.Empty
            : $"""
                    EXECUTE pg_catalog.format('GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA "core" TO %I', '{safeAppLit}');
                    IF v_can_set_migrator_defaults THEN
                        EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA "core" GRANT EXECUTE ON FUNCTIONS TO %I', '{safeMigratorLit}', '{safeAppLit}');
                    END IF;
                    EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES IN SCHEMA "core" GRANT EXECUTE ON FUNCTIONS TO %I', '{safeAppLit}');

                    IF pg_catalog.to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
                        IF v_caller_is_super THEN
                            EXECUTE pg_catalog.format('ALTER TABLE public."__EFMigrationsHistory" OWNER TO %I', '{safeMigratorLit}');
                        END IF;
                        REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM PUBLIC;
                        EXECUTE pg_catalog.format('REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM %I', '{safeAppLit}');
                        EXECUTE pg_catalog.format('GRANT ALL ON TABLE public."__EFMigrationsHistory" TO %I', '{safeMigratorLit}');
                        ALTER TABLE public."__EFMigrationsHistory" ENABLE ROW LEVEL SECURITY;
                    END IF;
                """;

        var grantsSql = $"""
            DO $scripe_dev_grants$
            DECLARE
                v_db text := pg_catalog.current_database();
                v_caller_is_super boolean := false;
                v_can_set_migrator_defaults boolean := false;
                v_schema text;
                v_schemas text[] := ARRAY[{schemaArraySql}];
                v_obj record;
            BEGIN
                SELECT r.rolsuper INTO v_caller_is_super
                FROM pg_catalog.pg_roles r
                WHERE r.rolname = current_user;

                v_can_set_migrator_defaults := v_caller_is_super OR pg_catalog.pg_has_role(current_user, '{safeMigratorLit}', 'MEMBER');

                {databasePrivilegesSql}
                FOREACH v_schema IN ARRAY v_schemas
                LOOP
                    {createSchemasSql}
                    EXECUTE pg_catalog.format('GRANT USAGE ON SCHEMA %I TO %I', v_schema, '{safeAppLit}');
                    EXECUTE pg_catalog.format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO %I', v_schema, '{safeAppLit}');
                    EXECUTE pg_catalog.format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO %I', v_schema, '{safeAppLit}');
                    IF pg_catalog.to_regclass(pg_catalog.format('%I.%I', v_schema, '__EFMigrationsHistory')) IS NOT NULL THEN
                        EXECUTE pg_catalog.format('REVOKE ALL ON TABLE %I."__EFMigrationsHistory" FROM %I', v_schema, '{safeAppLit}');
                    END IF;

                    IF v_can_set_migrator_defaults THEN
                        EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO %I', '{safeMigratorLit}', v_schema, '{safeAppLit}');
                        EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO %I', '{safeMigratorLit}', v_schema, '{safeAppLit}');
                    END IF;
                    EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO %I', v_schema, '{safeAppLit}');
                    EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO %I', v_schema, '{safeAppLit}');

                    EXECUTE pg_catalog.format('GRANT ALL ON SCHEMA %I TO %I', v_schema, '{safeMigratorLit}');
                    EXECUTE pg_catalog.format('GRANT ALL ON ALL TABLES IN SCHEMA %I TO %I', v_schema, '{safeMigratorLit}');
                    EXECUTE pg_catalog.format('GRANT ALL ON ALL SEQUENCES IN SCHEMA %I TO %I', v_schema, '{safeMigratorLit}');
                END LOOP;

                {sharedPrivilegesSql}
            END
            $scripe_dev_grants$;
            """;

        return
        [
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{migratorRoleName}, {appRoleName}",
                Description: $"Create/harden local development '{migratorRoleName}' and least-privilege '{appRoleName}' (verified rolsuper=false, rolbypassrls=false)",
                Sql: createRolesSql
            ),
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{appRoleName} schema/table grants",
                Description: grantsOnly
                    ? $"Apply grants to existing schemas for '{appRoleName}' and '{migratorRoleName}'"
                    : $"Create all 23 SCRIPE+Hangfire schemas, transfer ownership to '{migratorRoleName}', grant least-privilege DML/sequences/default privileges to '{appRoleName}', and lock down __EFMigrationsHistory",
                Sql: grantsSql
            ),
        ];
    }
}
