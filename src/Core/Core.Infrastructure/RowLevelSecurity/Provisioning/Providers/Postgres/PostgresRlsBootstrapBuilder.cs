namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;

/// <summary>
/// Builds idempotent PostgreSQL RLS bootstrap DDL: <c>core</c> schema, search_path-hardened
/// <c>core.rls_*()</c> helper functions, least-privilege grants, and <c>__EFMigrationsHistory</c> lockdown.
/// </summary>
internal static class PostgresRlsBootstrapBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements() =>
        [
            new(
                Category: "Bootstrap",
                TargetObject: "core",
                Description: "Ensure core schema exists for PostgreSQL RLS helper functions",
                Sql: "CREATE SCHEMA IF NOT EXISTS \"core\";"
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_current_tenant_id()",
                Description: "Create immutable search_path-hardened helper returning current transaction tenant UUID",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_current_tenant_id()
                RETURNS pg_catalog.uuid
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT NULLIF(
                        pg_catalog.btrim(pg_catalog.current_setting('app.current_tenant_id', true)),
                        ''
                    )::pg_catalog.uuid;
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_home_tenant_id()",
                Description: "Create search_path-hardened helper returning sovereign admin home tenant UUID",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_home_tenant_id()
                RETURNS pg_catalog.uuid
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT NULLIF(
                        pg_catalog.btrim(pg_catalog.current_setting('app.home_tenant_id', true)),
                        ''
                    )::pg_catalog.uuid;
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_allowed_tenant_ids()",
                Description: "Create search_path-hardened helper returning allowed multi-tenant UUID array",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_allowed_tenant_ids()
                RETURNS pg_catalog.uuid[]
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT CASE
                        WHEN NULLIF(
                            pg_catalog.btrim(pg_catalog.current_setting('app.allowed_tenant_ids', true)),
                            ''
                        ) IS NULL THEN ARRAY[]::pg_catalog.uuid[]
                        ELSE pg_catalog.string_to_array(
                            pg_catalog.btrim(pg_catalog.current_setting('app.allowed_tenant_ids', true)),
                            ','
                        )::pg_catalog.uuid[]
                    END;
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_is_platform_scope()",
                Description: "Create search_path-hardened helper returning platform-scope boolean flag",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_is_platform_scope()
                RETURNS pg_catalog.bool
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT COALESCE(
                        pg_catalog.current_setting('app.is_platform_scope', true),
                        'false'
                    ) = 'true';
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_is_bypass()",
                Description: "Create search_path-hardened helper returning explicit audited RLS bypass flag",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_is_bypass()
                RETURNS pg_catalog.bool
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT COALESCE(
                        pg_catalog.current_setting('app.rls_bypass', true),
                        'false'
                    ) = 'true';
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_bypass_active()",
                Description: "Create compatibility alias for core.rls_is_bypass()",
                Sql: """
                CREATE OR REPLACE FUNCTION "core".rls_bypass_active()
                RETURNS pg_catalog.bool
                LANGUAGE sql
                STABLE
                PARALLEL SAFE
                SET search_path = ''
                AS $$
                    SELECT "core".rls_is_bypass();
                $$;
                """
            ),
            new(
                Category: "Bootstrap",
                TargetObject: "core.rls_*() grants",
                Description: "Harden EXECUTE privileges on core RLS helper functions",
                Sql: """
                DO $scripe_rls_grants$
                DECLARE
                    v_role text;
                BEGIN
                    REVOKE ALL ON FUNCTION "core".rls_current_tenant_id() FROM PUBLIC;
                    REVOKE ALL ON FUNCTION "core".rls_home_tenant_id() FROM PUBLIC;
                    REVOKE ALL ON FUNCTION "core".rls_allowed_tenant_ids() FROM PUBLIC;
                    REVOKE ALL ON FUNCTION "core".rls_is_platform_scope() FROM PUBLIC;
                    REVOKE ALL ON FUNCTION "core".rls_is_bypass() FROM PUBLIC;
                    REVOKE ALL ON FUNCTION "core".rls_bypass_active() FROM PUBLIC;

                    FOREACH v_role IN ARRAY ARRAY['anon', 'authenticated']
                    LOOP
                        IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = v_role) THEN
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_current_tenant_id() FROM %I', v_role);
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_home_tenant_id() FROM %I', v_role);
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_allowed_tenant_ids() FROM %I', v_role);
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_is_platform_scope() FROM %I', v_role);
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_is_bypass() FROM %I', v_role);
                            EXECUTE pg_catalog.format('REVOKE ALL ON FUNCTION "core".rls_bypass_active() FROM %I', v_role);
                        END IF;
                    END LOOP;

                    FOREACH v_role IN ARRAY ARRAY['scripe_app', 'service_role']
                    LOOP
                        IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = v_role) THEN
                            EXECUTE pg_catalog.format('GRANT USAGE ON SCHEMA "core" TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_current_tenant_id() TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_home_tenant_id() TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_allowed_tenant_ids() TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_is_platform_scope() TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_is_bypass() TO %I', v_role);
                            EXECUTE pg_catalog.format('GRANT EXECUTE ON FUNCTION "core".rls_bypass_active() TO %I', v_role);
                        END IF;
                    END LOOP;
                END
                $scripe_rls_grants$;
                """
            ),
            new(
                Category: "MigrationsLockdown",
                TargetObject: "public.\"__EFMigrationsHistory\"",
                Description: "Lock down EF migrations history table from public/anon/authenticated/runtime roles and enable RLS",
                Sql: """
                DO $scripe_rls_efhist$
                DECLARE
                    v_role text;
                BEGIN
                    IF pg_catalog.to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
                        REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM PUBLIC;
                        FOREACH v_role IN ARRAY ARRAY['anon', 'authenticated', 'scripe_app']
                        LOOP
                            IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = v_role) THEN
                                EXECUTE pg_catalog.format(
                                    'REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM %I',
                                    v_role
                                );
                            END IF;
                        END LOOP;
                        ALTER TABLE public."__EFMigrationsHistory" ENABLE ROW LEVEL SECURITY;
                    END IF;
                END
                $scripe_rls_efhist$;
                """
            ),
        ];
}
