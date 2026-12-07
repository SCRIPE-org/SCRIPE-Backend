using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

public sealed partial class RlsPolicyProvisioner
{
    private static readonly string[] PostgresDefaultSchemas =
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

    private static IReadOnlyList<RlsDdlStatement> BuildPostgresBootstrapStatements()
    {
        var statements = new List<RlsDdlStatement>
        {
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
        };

        return statements;
    }

    private static IReadOnlyList<RlsDdlStatement> BuildPostgresModuleStatements(
        string moduleName,
        IReadOnlyList<ResolvedRlsTableSpec> tables,
        RlsEnforcementMode mode
    )
    {
        var statements = new List<RlsDdlStatement>();

        foreach (var table in tables)
        {
            if (!table.RequiresRlsPolicy)
            {
                continue;
            }

            var qSchema = QuotePg(table.Schema);
            var qTable = QuotePg(table.TableName);
            var fullTable = $"{qSchema}.{qTable}";
            var regClassLiteral = EscapeSqlLiteral(fullTable);

            if (mode == RlsEnforcementMode.Off)
            {
                var offSql = $"""
                    DO $scripe_rls$
                    BEGIN
                        IF pg_catalog.to_regclass('{regClassLiteral}') IS NOT NULL THEN
                            DROP POLICY IF EXISTS "rls_select" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_insert" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_update" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_delete" ON {fullTable};
                            ALTER TABLE {fullTable} NO FORCE ROW LEVEL SECURITY;
                            ALTER TABLE {fullTable} DISABLE ROW LEVEL SECURITY;
                        END IF;
                    END
                    $scripe_rls$;
                    """;

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: fullTable,
                        Description: $"Disable RLS and drop policies on {fullTable} ({table.Spec.Tier})",
                        Sql: offSql
                    )
                );
                continue;
            }

            if (mode == RlsEnforcementMode.Audit)
            {
                var auditSql = $"""
                    DO $scripe_rls$
                    BEGIN
                        IF pg_catalog.to_regclass('{regClassLiteral}') IS NOT NULL THEN
                            ALTER TABLE {fullTable} ENABLE ROW LEVEL SECURITY;
                            ALTER TABLE {fullTable} NO FORCE ROW LEVEL SECURITY;
                            DROP POLICY IF EXISTS "rls_select" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_insert" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_update" ON {fullTable};
                            DROP POLICY IF EXISTS "rls_delete" ON {fullTable};
                            CREATE POLICY "rls_select" ON {fullTable} FOR SELECT USING (true);
                            CREATE POLICY "rls_insert" ON {fullTable} FOR INSERT WITH CHECK (true);
                            CREATE POLICY "rls_update" ON {fullTable} FOR UPDATE USING (true) WITH CHECK (true);
                            CREATE POLICY "rls_delete" ON {fullTable} FOR DELETE USING (true);
                        END IF;
                    END
                    $scripe_rls$;
                    """;

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: fullTable,
                        Description: $"Apply audit-mode RLS policies on {fullTable} ({table.Spec.Tier})",
                        Sql: auditSql
                    )
                );
                continue;
            }

            var (readPredicate, insertPredicate, updateDeletePredicate) = BuildPostgresPredicates(table);

            var enforceSql = $"""
                DO $scripe_rls$
                BEGIN
                    IF pg_catalog.to_regclass('{regClassLiteral}') IS NOT NULL THEN
                        ALTER TABLE {fullTable} ENABLE ROW LEVEL SECURITY;
                        ALTER TABLE {fullTable} FORCE ROW LEVEL SECURITY;
                        DROP POLICY IF EXISTS "rls_select" ON {fullTable};
                        DROP POLICY IF EXISTS "rls_insert" ON {fullTable};
                        DROP POLICY IF EXISTS "rls_update" ON {fullTable};
                        DROP POLICY IF EXISTS "rls_delete" ON {fullTable};
                        CREATE POLICY "rls_select" ON {fullTable}
                            FOR SELECT
                            USING ({readPredicate});
                        CREATE POLICY "rls_insert" ON {fullTable}
                            FOR INSERT
                            WITH CHECK ({insertPredicate});
                        CREATE POLICY "rls_update" ON {fullTable}
                            FOR UPDATE
                            USING ({updateDeletePredicate})
                            WITH CHECK ({updateDeletePredicate});
                        CREATE POLICY "rls_delete" ON {fullTable}
                            FOR DELETE
                            USING ({updateDeletePredicate});
                    END IF;
                END
                $scripe_rls$;
                """;

            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: fullTable,
                    Description: $"Enable, force, and create {table.Spec.Tier} RLS policies on {fullTable} ({moduleName})",
                    Sql: enforceSql
                )
            );
        }

        return statements;
    }

    private static (string ReadPredicate, string InsertPredicate, string UpdateDeletePredicate) BuildPostgresPredicates(
        ResolvedRlsTableSpec table
    )
    {
        const string bypass = "(SELECT \"core\".rls_is_bypass())";
        const string curTid = "(SELECT \"core\".rls_current_tenant_id())";
        const string homeTid = "(SELECT \"core\".rls_home_tenant_id())";
        const string allowedTids =
            "COALESCE((SELECT \"core\".rls_allowed_tenant_ids()), ARRAY[]::pg_catalog.uuid[])";
        const string isPlat = "(SELECT \"core\".rls_is_platform_scope())";

        switch (table.Spec.Tier)
        {
            case RlsTableTier.StrictTenant:
            {
                var col = QuotePg(RequireTenantColumn(table));
                var readPred = $"{bypass} OR ({col} = {curTid} OR {col} = ANY({allowedTids}))";
                var writePred = $"{bypass} OR ({col} = {curTid})";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.HybridStrict:
            {
                var col = QuotePg(RequireTenantColumn(table));
                var readTenantParts = new List<string>
                {
                    $"{col} = {curTid}",
                    $"{col} = ANY({allowedTids})",
                };
                var writeTenantParts = new List<string> { $"{col} = {curTid}" };
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    readTenantParts.Add($"{col} = {homeTid}");
                    writeTenantParts.Add($"{col} = {homeTid}");
                }

                var readClauses = new List<string>
                {
                    bypass,
                    $"({string.Join(" OR ", readTenantParts)})",
                };
                var writeClauses = new List<string>
                {
                    bypass,
                    $"({string.Join(" OR ", writeTenantParts)})",
                };
                if (table.IsTenantColumnNullable)
                {
                    readClauses.Add($"({col} IS NULL AND {isPlat})");
                    writeClauses.Add($"({col} IS NULL AND {isPlat})");
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var col = QuotePg(RequireTenantColumn(table));
                var readTenantMatch = $"({col} = {curTid} OR {col} = ANY({allowedTids}))";
                var writeTenantMatch = $"({col} = {curTid})";
                var platformNull = $"({col} IS NULL AND {isPlat})";

                var globalRead = !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName)
                    ? $"({col} IS NULL AND {QuotePg(table.GlobalFlagColumnName)} = TRUE)"
                    : $"({col} IS NULL)";

                var readClauses = new List<string> { bypass, readTenantMatch, globalRead };
                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readClauses.Add(
                        FormatPostgresPublicReadClause(
                            QuotePg(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                readClauses.Add(table.Spec.AllowPlatformScope ? isPlat : platformNull);

                var writeClauses = new List<string>
                {
                    bypass,
                    writeTenantMatch,
                    table.Spec.AllowPlatformScope ? isPlat : platformNull,
                };

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var col = QuotePg(RequireTenantColumn(table));
                var readTenantMatch = $"({col} = {curTid} OR {col} = ANY({allowedTids}))";
                var writeTenantMatch = $"({col} = {curTid})";
                var emptyGuidPlat = $"({col} = '{EmptyGuidLiteral}'::pg_catalog.uuid AND {isPlat})";
                var nullablePlat = table.IsTenantColumnNullable
                    ? $" OR ({col} IS NULL AND {isPlat})"
                    : string.Empty;

                var readPred = $"{bypass} OR {readTenantMatch} OR {emptyGuidPlat}{nullablePlat}";
                var writePred = $"{bypass} OR {writeTenantMatch} OR {emptyGuidPlat}{nullablePlat}";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var col = QuotePg(RequireTenantColumn(table));
                var readTenantMatch =
                    $"({col} = {curTid} OR {col} = ANY({allowedTids}) OR {col} = {homeTid})";
                var writeTenantMatch = $"({col} = {curTid} OR {col} = {homeTid})";
                var nullablePlat = table.IsTenantColumnNullable
                    ? $" OR ({col} IS NULL AND {isPlat})"
                    : string.Empty;

                var readPred = $"{bypass} OR {readTenantMatch}{nullablePlat}";
                var writePred = $"{bypass} OR {writeTenantMatch}{nullablePlat}";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.ChildParentScoped:
            {
                var readClauses = new List<string> { bypass };
                var writeClauses = new List<string> { bypass };

                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readClauses.Add(
                        FormatPostgresPublicReadClause(
                            QuotePg(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                var primaryRead = BuildPostgresParentExistsClause(table, table.ParentChain, isWrite: false);
                var primaryWrite = BuildPostgresParentExistsClause(table, table.ParentChain, isWrite: true);
                readClauses.Add(primaryRead);
                writeClauses.Add(primaryWrite);

                if (table.SecondaryParentHop is not null)
                {
                    readClauses.Add(
                        BuildPostgresParentExistsClause(table, [table.SecondaryParentHop], isWrite: false)
                    );
                    writeClauses.Add(
                        BuildPostgresParentExistsClause(table, [table.SecondaryParentHop], isWrite: true)
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    readClauses.Add(isPlat);
                    writeClauses.Add(isPlat);
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformOnly:
            {
                var platOnly = $"{bypass} OR {isPlat}";
                return (platOnly, platOnly, platOnly);
            }

            case RlsTableTier.PlatformGlobalWriteFenced:
            {
                var platWrite = $"{bypass} OR {isPlat}";
                return ("true", platWrite, platWrite);
            }

            case RlsTableTier.OutboxWriteAppend:
            {
                var platOnly = $"{bypass} OR {isPlat}";
                var appendInsert = $"{bypass} OR {isPlat} OR ({curTid} IS NOT NULL)";
                return (platOnly, appendInsert, platOnly);
            }

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' on '{table.Spec.EntityClrName}' cannot generate table predicates."
                );
        }
    }

    private static string FormatPostgresPublicReadClause(string colExpr, int? intValue) =>
        intValue.HasValue ? $"({colExpr} = {intValue.Value})" : $"({colExpr} = TRUE)";

    private static string BuildPostgresParentExistsClause(
        ResolvedRlsTableSpec childTable,
        IReadOnlyList<ResolvedRlsParentHop> chain,
        bool isWrite
    )
    {
        if (chain.Count == 0)
        {
            throw new InvalidOperationException(
                $"ChildParentScoped table '{childTable.Schema}.{childTable.TableName}' has an empty parent chain."
            );
        }

        var outerTableRef = $"{QuotePg(childTable.Schema)}.{QuotePg(childTable.TableName)}";
        var firstHop = chain[0];
        var outerFkRef = $"{outerTableRef}.{QuotePg(firstHop.FkColumnName)}";
        var sb = new StringBuilder();
        if (firstHop.IsFkColumnNullable)
        {
            sb.Append('(');
            sb.Append(outerFkRef);
            sb.Append(" IS NOT NULL AND ");
        }

        sb.Append("EXISTS (SELECT 1 FROM ");
        sb.Append(QuotePg(firstHop.ParentSchema));
        sb.Append('.');
        sb.Append(QuotePg(firstHop.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            var prevAlias = $"p{i - 1}";
            var curAlias = $"p{i}";
            sb.Append(" INNER JOIN ");
            sb.Append(QuotePg(hop.ParentSchema));
            sb.Append('.');
            sb.Append(QuotePg(hop.ParentTableName));
            sb.Append(' ');
            sb.Append(curAlias);
            sb.Append(" ON ");
            sb.Append(curAlias);
            sb.Append('.');
            sb.Append(QuotePg(hop.ParentKeyColumnName));
            sb.Append(" = ");
            sb.Append(prevAlias);
            sb.Append('.');
            sb.Append(QuotePg(hop.FkColumnName));
        }

        var rootHop = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootPredicate = BuildPostgresParentRootPredicate(
            rootHop,
            rootAlias,
            isWrite,
            childTable.Spec.InheritParentGlobalRead
        );

        var parentPredicates = new List<string>();
        if (!isWrite && childTable.Spec.InheritParentGlobalRead)
        {
            for (var i = 0; i < chain.Count; i++)
            {
                var hop = chain[i];
                if (!string.IsNullOrWhiteSpace(hop.ParentPublicReadColumnName))
                {
                    parentPredicates.Add(
                        FormatPostgresPublicReadClause(
                            $"p{i}.{QuotePg(hop.ParentPublicReadColumnName)}",
                            hop.ParentPublicReadIntValue
                        )
                    );
                }
            }
        }

        parentPredicates.Add(rootPredicate);

        sb.Append(" WHERE p0.");
        sb.Append(QuotePg(firstHop.ParentKeyColumnName));
        sb.Append(" = ");
        sb.Append(outerFkRef);
        sb.Append(" AND (");
        sb.Append(string.Join(" OR ", parentPredicates));
        sb.Append("))");

        if (firstHop.IsFkColumnNullable)
        {
            sb.Append(')');
        }

        return sb.ToString();
    }

    private static string BuildPostgresParentRootPredicate(
        ResolvedRlsParentHop rootHop,
        string alias,
        bool isWrite,
        bool inheritParentGlobalRead
    )
    {
        if (string.IsNullOrWhiteSpace(rootHop.ParentTenantColumnName))
        {
            throw new InvalidOperationException(
                $"Root parent entity '{rootHop.ParentEntityClrName}' in parent chain does not have a resolved tenant column."
            );
        }

        const string curTid = "(SELECT \"core\".rls_current_tenant_id())";
        const string homeTid = "(SELECT \"core\".rls_home_tenant_id())";
        const string allowedTids =
            "COALESCE((SELECT \"core\".rls_allowed_tenant_ids()), ARRAY[]::pg_catalog.uuid[])";
        const string isPlat = "(SELECT \"core\".rls_is_platform_scope())";

        var col = $"{alias}.{QuotePg(rootHop.ParentTenantColumnName)}";
        var parts = new List<string> { $"{col} = {curTid}" };
        if (!isWrite)
        {
            parts.Add($"{col} = ANY({allowedTids})");
        }

        if (rootHop.ParentAllowSovereignHomeTenant)
        {
            parts.Add($"{col} = {homeTid}");
        }

        var clauses = new List<string> { $"({string.Join(" OR ", parts)})" };

        if (
            rootHop.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            var globalClause = !string.IsNullOrWhiteSpace(rootHop.ParentGlobalFlagColumnName)
                ? $"({col} IS NULL AND {alias}.{QuotePg(rootHop.ParentGlobalFlagColumnName)} = TRUE)"
                : $"({col} IS NULL)";
            clauses.Add(globalClause);
        }

        if (rootHop.ParentTenantColumnNullable)
        {
            clauses.Add($"({col} IS NULL AND {isPlat})");
        }

        return string.Join(" OR ", clauses);
    }

    private static IReadOnlyList<RlsDdlStatement> BuildPostgresDevRoleSetupSql(
        string appRoleName,
        string migratorRoleName,
        string? appRolePassword,
        string? migratorRolePassword
    )
    {
        var effectiveAppPwd = EscapeSqlLiteral(
            string.IsNullOrWhiteSpace(appRolePassword) ? "ScripeDev_RlsApp_2026!" : appRolePassword
        );
        var effectiveMigratorPwd = EscapeSqlLiteral(
            string.IsNullOrWhiteSpace(migratorRolePassword)
                ? "ScripeDev_Migrator_2026!"
                : migratorRolePassword
        );
        var safeAppLit = EscapeSqlLiteral(appRoleName);
        var safeMigratorLit = EscapeSqlLiteral(migratorRoleName);

        var schemaArraySql = string.Join(
            ", ",
            PostgresDefaultSchemas.Select(s => $"'{EscapeSqlLiteral(s)}'")
        );

        var createRolesSql = $"""
            DO $scripe_dev_roles$
            DECLARE
                v_caller_is_super boolean := false;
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
                    EXECUTE pg_catalog.format(
                        'ALTER ROLE %I WITH LOGIN NOCREATEDB NOCREATEROLE',
                        '{safeAppLit}'
                    );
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

                EXECUTE pg_catalog.format('GRANT CONNECT ON DATABASE %I TO %I', v_db, '{safeMigratorLit}');
                EXECUTE pg_catalog.format('GRANT CONNECT ON DATABASE %I TO %I', v_db, '{safeAppLit}');
                EXECUTE pg_catalog.format('GRANT ALL ON SCHEMA public TO %I', '{safeMigratorLit}');
                -- Do NOT grant USAGE on public to runtime role; revoke CREATE on public explicitly.
                EXECUTE pg_catalog.format('REVOKE CREATE ON SCHEMA public FROM %I', '{safeAppLit}');

                FOREACH v_schema IN ARRAY v_schemas
                LOOP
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
                        LOOP
                            IF v_obj.relkind = 'S' THEN
                                EXECUTE pg_catalog.format('ALTER SEQUENCE %I.%I OWNER TO %I', v_schema, v_obj.relname, '{safeMigratorLit}');
                            ELSE
                                EXECUTE pg_catalog.format('ALTER TABLE %I.%I OWNER TO %I', v_schema, v_obj.relname, '{safeMigratorLit}');
                            END IF;
                        END LOOP;
                    END IF;

                    EXECUTE pg_catalog.format('GRANT USAGE ON SCHEMA %I TO %I', v_schema, '{safeAppLit}');
                    EXECUTE pg_catalog.format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO %I', v_schema, '{safeAppLit}');
                    EXECUTE pg_catalog.format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO %I', v_schema, '{safeAppLit}');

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

                EXECUTE pg_catalog.format('GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA "core" TO %I', '{safeAppLit}');
                IF v_can_set_migrator_defaults THEN
                    EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES FOR ROLE %I IN SCHEMA "core" GRANT EXECUTE ON FUNCTIONS TO %I', '{safeMigratorLit}', '{safeAppLit}');
                END IF;
                EXECUTE pg_catalog.format('ALTER DEFAULT PRIVILEGES IN SCHEMA "core" GRANT EXECUTE ON FUNCTIONS TO %I', '{safeAppLit}');

                IF pg_catalog.to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
                    REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM PUBLIC;
                    EXECUTE pg_catalog.format('REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM %I', '{safeAppLit}');
                    ALTER TABLE public."__EFMigrationsHistory" ENABLE ROW LEVEL SECURITY;
                END IF;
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
                Description: $"Create all 23 SCRIPE+Hangfire schemas, transfer ownership to '{migratorRoleName}', grant least-privilege DML/sequences/default privileges to '{appRoleName}', and lock down __EFMigrationsHistory",
                Sql: grantsSql
            ),
        ];
    }

    private static string RequireTenantColumn(ResolvedRlsTableSpec table) =>
        table.TenantColumnName
        ?? throw new InvalidOperationException(
            $"Table '{table.Schema}.{table.TableName}' ({table.Spec.EntityClrName}, tier {table.Spec.Tier}) requires a resolved TenantColumnName."
        );
}
