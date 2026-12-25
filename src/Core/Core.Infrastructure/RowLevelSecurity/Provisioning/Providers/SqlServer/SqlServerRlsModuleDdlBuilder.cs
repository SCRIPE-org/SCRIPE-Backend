using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;

/// <summary>
/// Builds per-module SQL Server <c>SECURITY POLICY</c> and <c>WITH SCHEMABINDING</c> inline TVF
/// creation and FILTER/BLOCK binding statements.
/// </summary>
internal static class SqlServerRlsModuleDdlBuilder
{
    public static IReadOnlyList<RlsDdlStatement> BuildModuleStatements(
        string moduleName,
        IReadOnlyList<ResolvedRlsTableSpec> tables,
        RlsEnforcementMode mode
    )
    {
        var statements = new List<RlsDdlStatement>();
        var safeModule = RlsDdlIdentifierHelper.ValidateIdentifier(moduleName, nameof(moduleName));
        var policyName = $"RlsPolicy_{safeModule}";
        var qPolicy = $"[rls].[{policyName}]";

        statements.Add(BuildDropPolicyAndBoundTvfsStatement(tables, policyName, qPolicy));

        if (mode == RlsEnforcementMode.Off)
        {
            return statements;
        }

        var protectedTables = tables.Where(t => t.RequiresRlsPolicy).ToList();
        if (protectedTables.Count == 0)
        {
            return statements;
        }

        statements.Add(
            new RlsDdlStatement(
                Category: "SecurityPolicy",
                TargetObject: qPolicy,
                Description: $"Create SQL Server security policy {qPolicy} (STATE = ON, SCHEMABINDING = ON)",
                Sql: $"CREATE SECURITY POLICY {qPolicy} WITH (STATE = ON, SCHEMABINDING = ON);"
            )
        );

        foreach (var table in protectedTables)
        {
            AppendTableStatements(statements, table, qPolicy, mode);
        }

        return statements;
    }

    private static RlsDdlStatement BuildDropPolicyAndBoundTvfsStatement(
        IReadOnlyList<ResolvedRlsTableSpec> tables,
        string policyName,
        string qPolicy
    )
    {
        var currentTvfs = new List<string>();
        var moduleSchemas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var table in tables)
        {
            var safeSchema = RlsDdlIdentifierHelper.ValidateIdentifier(
                table.Schema,
                nameof(table.Schema)
            );
            var safeTable = RlsDdlIdentifierHelper.ValidateIdentifier(
                table.TableName,
                nameof(table.TableName)
            );
            moduleSchemas.Add(safeSchema);
            var hash8 = RlsDdlIdentifierHelper.ComputeDeterministicHash8(
                $"{safeSchema}.{safeTable}"
            );
            currentTvfs.Add($"N'fn_rls_r_{hash8}'");
            currentTvfs.Add($"N'fn_rls_i_{hash8}'");
            currentTvfs.Add($"N'fn_rls_w_{hash8}'");
        }

        var predicates = new List<string>
        {
            "EXISTS (SELECT 1 FROM @boundTvfs AS b WHERE b.tvf_name = o.name)",
        };
        if (currentTvfs.Count > 0)
        {
            predicates.Add(
                $"o.name IN ({string.Join(", ", currentTvfs.Distinct(StringComparer.Ordinal))})"
            );
        }

        if (moduleSchemas.Count > 0)
        {
            var schemaLiterals = string.Join(
                ", ",
                moduleSchemas
                    .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                    .Select(s => $"N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(s)}'")
            );
            predicates.Add(
                $"""
                EXISTS (
                        SELECT 1
                        FROM sys.sql_expression_dependencies AS d
                        WHERE d.referencing_id = o.object_id
                          AND d.is_schema_bound_reference = 1
                          AND (
                              d.referenced_schema_name IN ({schemaLiterals})
                              OR OBJECT_SCHEMA_NAME(d.referenced_id) IN ({schemaLiterals})
                          )
                    )
                """
            );
        }

        var predicateSql = string.Join(
            Environment.NewLine + "                          OR ",
            predicates
        );
        var escapedPolicy = RlsDdlIdentifierHelper.EscapeSqlLiteral(policyName);
        var escapedQualifiedPolicy = RlsDdlIdentifierHelper.EscapeSqlLiteral(qPolicy);

        // Capture TVFs referenced by qPolicy BEFORE dropping it (handles renamed non-child tables
        // whose old_hash8 TVFs have no sys.sql_expression_dependencies rows to module tables), then
        // drop captured + schema-bound + current-hash TVFs atomically via STRING_AGG.
        return new RlsDdlStatement(
            Category: "SecurityPolicy",
            TargetObject: qPolicy,
            Description: $"Drop SQL Server security policy {qPolicy} and all bound/orphaned [rls].[fn_rls_*] SCHEMABINDING inline TVFs",
            Sql: $"""
            DECLARE @boundTvfs TABLE (tvf_name sysname PRIMARY KEY);
            IF EXISTS (
                SELECT 1
                FROM sys.security_policies
                WHERE name = N'{escapedPolicy}'
                  AND schema_id = SCHEMA_ID(N'rls')
            )
            BEGIN
                INSERT INTO @boundTvfs (tvf_name)
                SELECT DISTINCT COALESCE(OBJECT_NAME(d.referenced_id), d.referenced_entity_name)
                FROM sys.sql_expression_dependencies AS d
                WHERE d.referencing_id = OBJECT_ID(N'{escapedQualifiedPolicy}')
                  AND COALESCE(d.referenced_schema_name, OBJECT_SCHEMA_NAME(d.referenced_id)) = N'rls'
                  AND COALESCE(OBJECT_NAME(d.referenced_id), d.referenced_entity_name) LIKE N'fn\_rls\_%' ESCAPE N'\';
                DROP SECURITY POLICY {qPolicy};
            END;
            IF SCHEMA_ID(N'rls') IS NOT NULL
            BEGIN
                DECLARE @dropTvfs nvarchar(max);
                SELECT @dropTvfs = STRING_AGG(
                    CAST(
                        N'DROP FUNCTION '
                        + QUOTENAME(OBJECT_SCHEMA_NAME(o.object_id))
                        + N'.'
                        + QUOTENAME(o.name)
                        + N';'
                        AS nvarchar(max)
                    ),
                    CHAR(10)
                )
                FROM sys.objects AS o
                WHERE o.schema_id = SCHEMA_ID(N'rls')
                  AND o.type = N'IF'
                  AND o.name LIKE N'fn\_rls\_%' ESCAPE N'\'
                  AND (
                      {predicateSql}
                  );
                IF @dropTvfs IS NOT NULL AND LEN(@dropTvfs) > 0
                    EXEC sys.sp_executesql @dropTvfs;
            END;
            """
        );
    }

    private static void AppendTableStatements(
        List<RlsDdlStatement> statements,
        ResolvedRlsTableSpec table,
        string qPolicy,
        RlsEnforcementMode mode
    )
    {
        var fullTable =
            $"{RlsDdlIdentifierHelper.QuoteSqlServer(table.Schema)}.{RlsDdlIdentifierHelper.QuoteSqlServer(table.TableName)}";
        var hash8 = RlsDdlIdentifierHelper.ComputeDeterministicHash8(
            $"{table.Schema}.{table.TableName}"
        );

        var qReadFn = $"[rls].[fn_rls_r_{hash8}]";
        var qInsertFn = $"[rls].[fn_rls_i_{hash8}]";
        var qWriteFn = $"[rls].[fn_rls_w_{hash8}]";

        if (mode == RlsEnforcementMode.Audit)
        {
            var (auditParams, auditArgs) = SqlServerRlsSignatureBuilder.BuildSignature(
                table,
                includeReadFlags: false
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: qReadFn,
                    Description: $"Create audit-mode SQL Server TVF {qReadFn} for {fullTable}",
                    Sql: $"""
                    CREATE OR ALTER FUNCTION {qReadFn}({auditParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN SELECT 1 AS fn_result;
                    """
                )
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "SecurityPolicy",
                    TargetObject: fullTable,
                    Description: $"Bind audit-mode SQL Server filter predicate on {fullTable}",
                    Sql: $"""
                    IF OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                        fullTable
                    )}', N'U') IS NOT NULL
                    BEGIN
                        ALTER SECURITY POLICY {qPolicy}
                            ADD FILTER PREDICATE {qReadFn}({auditArgs}) ON {fullTable};
                    END;
                    """
                )
            );
            return;
        }

        var hasDistinctInsert = table.Spec.Tier == RlsTableTier.OutboxWriteAppend;
        var (readParams, readArgs) = SqlServerRlsSignatureBuilder.BuildSignature(
            table,
            includeReadFlags: true
        );
        var readBody = SqlServerRlsPredicateBuilder.BuildPredicateBody(
            table,
            SqlServerPredicateOp.Read
        );
        var readSelectSql = string.Equals(readBody, "1 = 1", StringComparison.Ordinal)
            ? "SELECT 1 AS fn_result"
            : $"SELECT 1 AS fn_result\n                    WHERE {readBody}";

        statements.Add(
            new RlsDdlStatement(
                Category: "TablePolicy",
                TargetObject: qReadFn,
                Description: $"Create SCHEMABINDING read/filter TVF {qReadFn} for {fullTable} ({table.Spec.Tier})",
                Sql: SqlServerRlsSignatureBuilder.WrapTvfIfDependenciesExist(
                    table,
                    $"""
                    CREATE OR ALTER FUNCTION {qReadFn}({readParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN
                        {readSelectSql};
                    """
                )
            )
        );

        var (writeParams, writeArgs) = SqlServerRlsSignatureBuilder.BuildSignature(
            table,
            includeReadFlags: false
        );
        var writeBody = SqlServerRlsPredicateBuilder.BuildPredicateBody(
            table,
            SqlServerPredicateOp.UpdateDelete
        );
        statements.Add(
            new RlsDdlStatement(
                Category: "TablePolicy",
                TargetObject: qWriteFn,
                Description: $"Create SCHEMABINDING write/block TVF {qWriteFn} for {fullTable} ({table.Spec.Tier})",
                Sql: SqlServerRlsSignatureBuilder.WrapTvfIfDependenciesExist(
                    table,
                    $"""
                    CREATE OR ALTER FUNCTION {qWriteFn}({writeParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN
                        SELECT 1 AS fn_result
                        WHERE {writeBody};
                    """
                )
            )
        );

        var effectiveInsertFn = qWriteFn;
        var effectiveInsertArgs = writeArgs;

        if (hasDistinctInsert)
        {
            var insertBody = SqlServerRlsPredicateBuilder.BuildPredicateBody(
                table,
                SqlServerPredicateOp.Insert
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: qInsertFn,
                    Description: $"Create SCHEMABINDING append-insert TVF {qInsertFn} for {fullTable} ({table.Spec.Tier})",
                    Sql: $"""
                    CREATE OR ALTER FUNCTION {qInsertFn}({writeParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN
                        SELECT 1 AS fn_result
                        WHERE {insertBody};
                    """
                )
            );
            effectiveInsertFn = qInsertFn;
            effectiveInsertArgs = writeArgs;
        }

        var insertFnCheck = hasDistinctInsert
            ? $"\n                   AND OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(effectiveInsertFn)}', N'IF') IS NOT NULL"
            : string.Empty;

        statements.Add(
            new RlsDdlStatement(
                Category: "SecurityPolicy",
                TargetObject: fullTable,
                Description: $"Bind FILTER and BLOCK (AFTER INSERT / BEFORE UPDATE / AFTER UPDATE / BEFORE DELETE) predicates on {fullTable}",
                Sql: $"""
                IF OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                    fullTable
                )}', N'U') IS NOT NULL
                   AND OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                    qReadFn
                )}', N'IF') IS NOT NULL
                   AND OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(
                    qWriteFn
                )}', N'IF') IS NOT NULL{insertFnCheck}
                BEGIN
                    ALTER SECURITY POLICY {qPolicy}
                        ADD FILTER PREDICATE {qReadFn}({readArgs}) ON {fullTable},
                        ADD BLOCK PREDICATE {effectiveInsertFn}({effectiveInsertArgs}) ON {fullTable} AFTER INSERT,
                        ADD BLOCK PREDICATE {qWriteFn}({writeArgs}) ON {fullTable} BEFORE UPDATE,
                        ADD BLOCK PREDICATE {qWriteFn}({writeArgs}) ON {fullTable} AFTER UPDATE,
                        ADD BLOCK PREDICATE {qWriteFn}({writeArgs}) ON {fullTable} BEFORE DELETE;
                END;
                """
            )
        );
    }
}
