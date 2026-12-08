using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;

/// <summary>
/// Builds per-module PostgreSQL Row-Level Security DDL statements (<c>ENABLE</c>, <c>FORCE</c>, and
/// four per-command policies: <c>rls_select</c>, <c>rls_insert</c>, <c>rls_update</c>, <c>rls_delete</c>).
/// </summary>
internal static class PostgresRlsModuleDdlBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildModuleStatements(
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

            var qSchema = RlsDdlIdentifierHelper.QuotePg(table.Schema);
            var qTable = RlsDdlIdentifierHelper.QuotePg(table.TableName);
            var fullTable = $"{qSchema}.{qTable}";
            var regClassLiteral = RlsDdlIdentifierHelper.EscapeSqlLiteral(fullTable);

            if (mode == RlsEnforcementMode.Off)
            {
                statements.Add(BuildOffStatement(table, fullTable, regClassLiteral));
                continue;
            }

            if (mode == RlsEnforcementMode.Audit)
            {
                statements.Add(BuildAuditStatement(table, fullTable, regClassLiteral));
                continue;
            }

            statements.Add(BuildEnforceStatement(moduleName, table, fullTable, regClassLiteral));
        }

        return statements;
    }

    private static RlsDdlStatement BuildOffStatement(
        ResolvedRlsTableSpec table,
        string fullTable,
        string regClassLiteral
    ) =>
        new(
            Category: "TablePolicy",
            TargetObject: fullTable,
            Description: $"Disable RLS and drop policies on {fullTable} ({table.Spec.Tier})",
            Sql: $"""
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
            """
        );

    private static RlsDdlStatement BuildAuditStatement(
        ResolvedRlsTableSpec table,
        string fullTable,
        string regClassLiteral
    ) =>
        new(
            Category: "TablePolicy",
            TargetObject: fullTable,
            Description: $"Apply audit-mode RLS policies on {fullTable} ({table.Spec.Tier})",
            Sql: $"""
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
            """
        );

    private static RlsDdlStatement BuildEnforceStatement(
        string moduleName,
        ResolvedRlsTableSpec table,
        string fullTable,
        string regClassLiteral
    )
    {
        var (readPredicate, insertPredicate, updateDeletePredicate) =
            PostgresRlsPredicateBuilder.BuildPredicates(table);

        return new RlsDdlStatement(
            Category: "TablePolicy",
            TargetObject: fullTable,
            Description: $"Enable, force, and create {table.Spec.Tier} RLS policies on {fullTable} ({moduleName})",
            Sql: $"""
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
            """
        );
    }
}
