using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

public sealed partial class RlsPolicyProvisioner
{
    private static IReadOnlyList<RlsDdlStatement> BuildSqlServerBootstrapStatements() =>
    [
        new RlsDdlStatement(
            Category: "Bootstrap",
            TargetObject: "[rls]",
            Description: "Ensure [rls] schema exists for SQL Server SCHEMABINDING inline TVFs and security policies",
            Sql: "IF SCHEMA_ID(N'rls') IS NULL EXEC(N'CREATE SCHEMA [rls];');"
        ),
    ];

    private static IReadOnlyList<RlsDdlStatement> BuildSqlServerModuleStatements(
        string moduleName,
        IReadOnlyList<ResolvedRlsTableSpec> tables,
        RlsEnforcementMode mode
    )
    {
        var statements = new List<RlsDdlStatement>();
        var safeModule = ValidateIdentifier(moduleName, nameof(moduleName));
        var policyName = $"RlsPolicy_{safeModule}";
        var qPolicy = $"[rls].[{policyName}]";

        // Always drop the module's existing security policy first so SCHEMABINDING TVFs can be altered idempotently
        statements.Add(
            new RlsDdlStatement(
                Category: "SecurityPolicy",
                TargetObject: qPolicy,
                Description: $"Drop existing SQL Server security policy {qPolicy} before rebuilding predicates",
                Sql: $"""
                    IF EXISTS (
                        SELECT 1
                        FROM sys.security_policies
                        WHERE name = N'{EscapeSqlLiteral(policyName)}'
                          AND schema_id = SCHEMA_ID(N'rls')
                    )
                        DROP SECURITY POLICY {qPolicy};
                    """
            )
        );

        if (mode == RlsEnforcementMode.Off)
        {
            return statements;
        }

        var protectedTables = tables.Where(t => t.RequiresRlsPolicy).ToList();
        if (protectedTables.Count == 0)
        {
            return statements;
        }

        // Create empty module security policy, then attach predicates per existing table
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
            var qSchema = QuoteSqlServer(table.Schema);
            var qTable = QuoteSqlServer(table.TableName);
            var fullTable = $"{qSchema}.{qTable}";
            var hash8 = ComputeDeterministicHash8($"{table.Schema}.{table.TableName}");

            var readFnName = $"fn_rls_r_{hash8}";
            var insertFnName = $"fn_rls_i_{hash8}";
            var writeFnName = $"fn_rls_w_{hash8}";
            var qReadFn = $"[rls].[{readFnName}]";
            var qInsertFn = $"[rls].[{insertFnName}]";
            var qWriteFn = $"[rls].[{writeFnName}]";

            if (mode == RlsEnforcementMode.Audit)
            {
                var (auditParams, auditArgs) = BuildSqlServerSignature(table, includeReadFlags: false);
                var auditTvf = $"""
                    CREATE OR ALTER FUNCTION {qReadFn}({auditParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN SELECT 1 AS fn_result;
                    """;

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: qReadFn,
                        Description: $"Create audit-mode SQL Server TVF {qReadFn} for {fullTable}",
                        Sql: auditTvf
                    )
                );

                var auditAlter = $"""
                    IF OBJECT_ID(N'{EscapeSqlLiteral(fullTable)}', N'U') IS NOT NULL
                    BEGIN
                        ALTER SECURITY POLICY {qPolicy}
                            ADD FILTER PREDICATE {qReadFn}({auditArgs}) ON {fullTable};
                    END;
                    """;

                statements.Add(
                    new RlsDdlStatement(
                        Category: "SecurityPolicy",
                        TargetObject: fullTable,
                        Description: $"Bind audit-mode SQL Server filter predicate on {fullTable}",
                        Sql: auditAlter
                    )
                );
                continue;
            }

            var hasDistinctWrite = NeedsDistinctSqlServerWriteFunction(table);
            var hasDistinctInsert = table.Spec.Tier == RlsTableTier.OutboxWriteAppend;
            var (readParams, readArgs) = BuildSqlServerSignature(table, includeReadFlags: true);
            var readBody = BuildSqlServerPredicateBody(table, SqlServerPredicateOp.Read);

            var readSelectSql =
                string.Equals(readBody, "1 = 1", StringComparison.Ordinal)
                    ? "SELECT 1 AS fn_result"
                    : $"SELECT 1 AS fn_result\n                    WHERE {readBody}";

            var createReadTvfSql = WrapSqlServerTvfIfDependenciesExist(
                table,
                $"""
                CREATE OR ALTER FUNCTION {qReadFn}({readParams})
                RETURNS TABLE
                WITH SCHEMABINDING
                AS
                RETURN
                    {readSelectSql};
                """
            );

            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: qReadFn,
                    Description: $"Create SCHEMABINDING read/filter TVF {qReadFn} for {fullTable} ({table.Spec.Tier})",
                    Sql: createReadTvfSql
                )
            );

            var effectiveWriteFn = qReadFn;
            var effectiveWriteArgs = readArgs;
            var effectiveInsertFn = qReadFn;
            var effectiveInsertArgs = readArgs;

            if (hasDistinctWrite)
            {
                var (writeParams, writeArgs) = BuildSqlServerSignature(table, includeReadFlags: false);
                var writeBody = BuildSqlServerPredicateBody(table, SqlServerPredicateOp.UpdateDelete);
                var createWriteTvfSql = WrapSqlServerTvfIfDependenciesExist(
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
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: qWriteFn,
                        Description: $"Create SCHEMABINDING write/block TVF {qWriteFn} for {fullTable} ({table.Spec.Tier})",
                        Sql: createWriteTvfSql
                    )
                );

                effectiveWriteFn = qWriteFn;
                effectiveWriteArgs = writeArgs;
                effectiveInsertFn = qWriteFn;
                effectiveInsertArgs = writeArgs;
            }

            if (hasDistinctInsert)
            {
                var (insertParams, insertArgs) = BuildSqlServerSignature(table, includeReadFlags: false);
                var insertBody = BuildSqlServerPredicateBody(table, SqlServerPredicateOp.Insert);
                var createInsertTvfSql = $"""
                    CREATE OR ALTER FUNCTION {qInsertFn}({insertParams})
                    RETURNS TABLE
                    WITH SCHEMABINDING
                    AS
                    RETURN
                        SELECT 1 AS fn_result
                        WHERE {insertBody};
                    """;

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: qInsertFn,
                        Description: $"Create SCHEMABINDING append-insert TVF {qInsertFn} for {fullTable} ({table.Spec.Tier})",
                        Sql: createInsertTvfSql
                    )
                );

                effectiveInsertFn = qInsertFn;
                effectiveInsertArgs = insertArgs;
            }

            var insertFnCheck = hasDistinctInsert
                ? $"\n                   AND OBJECT_ID(N'{EscapeSqlLiteral(effectiveInsertFn)}', N'IF') IS NOT NULL"
                : string.Empty;

            var bindPredicatesSql = $"""
                IF OBJECT_ID(N'{EscapeSqlLiteral(fullTable)}', N'U') IS NOT NULL
                   AND OBJECT_ID(N'{EscapeSqlLiteral(qReadFn)}', N'IF') IS NOT NULL
                   AND OBJECT_ID(N'{EscapeSqlLiteral(effectiveWriteFn)}', N'IF') IS NOT NULL{insertFnCheck}
                BEGIN
                    ALTER SECURITY POLICY {qPolicy}
                        ADD FILTER PREDICATE {qReadFn}({readArgs}) ON {fullTable},
                        ADD BLOCK PREDICATE {effectiveInsertFn}({effectiveInsertArgs}) ON {fullTable} AFTER INSERT,
                        ADD BLOCK PREDICATE {effectiveWriteFn}({effectiveWriteArgs}) ON {fullTable} BEFORE UPDATE,
                        ADD BLOCK PREDICATE {effectiveWriteFn}({effectiveWriteArgs}) ON {fullTable} AFTER UPDATE,
                        ADD BLOCK PREDICATE {effectiveWriteFn}({effectiveWriteArgs}) ON {fullTable} BEFORE DELETE;
                END;
                """;

            statements.Add(
                new RlsDdlStatement(
                    Category: "SecurityPolicy",
                    TargetObject: fullTable,
                    Description: $"Bind FILTER and BLOCK (AFTER INSERT / BEFORE UPDATE / AFTER UPDATE / BEFORE DELETE) predicates on {fullTable}",
                    Sql: bindPredicatesSql
                )
            );
        }

        return statements;
    }

    private enum SqlServerPredicateOp
    {
        Read,
        Insert,
        UpdateDelete,
    }

    private static bool NeedsDistinctSqlServerWriteFunction(ResolvedRlsTableSpec table) =>
        // Every protected table binds distinct fn_rls_r_* (FILTER) and fn_rls_w_* (BLOCK) TVFs so
        // read-only hierarchy / global-read rules can never leak into write BLOCK predicates.
        table.RequiresRlsPolicy;

    private static (string Parameters, string Arguments) BuildSqlServerSignature(
        ResolvedRlsTableSpec table,
        bool includeReadFlags
    )
    {
        if (
            table.Spec.Tier
            is RlsTableTier.PlatformOnly
                or RlsTableTier.PlatformGlobalWriteFenced
                or RlsTableTier.OutboxWriteAppend
        )
        {
            var pkCol = table.PrimaryKeyColumnName ?? "Id";
            var pkType = NormalizeSqlServerParamType(table.PrimaryKeyColumnStoreType);
            return ($"@RowKey {pkType}", QuoteSqlServer(pkCol));
        }

        if (table.Spec.Tier == RlsTableTier.ChildParentScoped)
        {
            var firstHop = table.ParentChain[0];
            var fkType = NormalizeSqlServerParamType(firstHop.FkColumnStoreType);
            var paramList = new List<string> { $"@FkKey {fkType}" };
            var argList = new List<string> { QuoteSqlServer(firstHop.FkColumnName) };

            if (table.SecondaryParentHop is not null)
            {
                var secType = NormalizeSqlServerParamType(table.SecondaryParentHop.FkColumnStoreType);
                paramList.Add($"@SecFkKey {secType}");
                argList.Add(QuoteSqlServer(table.SecondaryParentHop.FkColumnName));
            }

            if (includeReadFlags && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
            {
                var pubType = ResolveSqlServerPublicReadParamType(table);
                paramList.Add($"@PublicReadVal {pubType}");
                argList.Add(QuoteSqlServer(table.PublicReadColumnName));
            }

            return (string.Join(", ", paramList), string.Join(", ", argList));
        }

        var tenantCol = RequireTenantColumn(table);
        var directParams = new List<string> { "@TenantId uniqueidentifier" };
        var directArgs = new List<string> { QuoteSqlServer(tenantCol) };

        if (includeReadFlags && !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName))
        {
            directParams.Add("@GlobalFlag bit");
            directArgs.Add(QuoteSqlServer(table.GlobalFlagColumnName));
        }

        if (includeReadFlags && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
        {
            var pubType = ResolveSqlServerPublicReadParamType(table);
            directParams.Add($"@PublicReadVal {pubType}");
            directArgs.Add(QuoteSqlServer(table.PublicReadColumnName));
        }

        return (string.Join(", ", directParams), string.Join(", ", directArgs));
    }

    private static string ResolveSqlServerPublicReadParamType(ResolvedRlsTableSpec table)
    {
        if (!string.IsNullOrWhiteSpace(table.PublicReadColumnStoreType))
        {
            return NormalizeSqlServerParamType(table.PublicReadColumnStoreType);
        }

        return table.Spec.PublicReadIntValue.HasValue ? "int" : "bit";
    }

    private static string FormatSqlServerPublicReadClause(string expr, int? intValue) =>
        intValue.HasValue ? $"({expr} = {intValue.Value})" : $"({expr} = 1)";

    private static string BuildSqlServerPredicateBody(
        ResolvedRlsTableSpec table,
        SqlServerPredicateOp op
    )
    {
        var isWrite = op != SqlServerPredicateOp.Read;
        const string bypass = "CONVERT(nvarchar(10), SESSION_CONTEXT(N'scripe_rls_bypass')) = N'true'";
        const string curTid = "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_tenant_id'))";
        const string homeTid = "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_home_tenant_id'))";
        const string isPlat = "CONVERT(nvarchar(10), SESSION_CONTEXT(N'scripe_is_platform_scope')) = N'true'";
        const string allowedMatch =
            "EXISTS (SELECT 1 FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'scripe_allowed_tenant_ids') AS nvarchar(max)), N',') s WHERE TRY_CONVERT(uniqueidentifier, LTRIM(RTRIM(s.[value]))) = @TenantId)";

        switch (table.Spec.Tier)
        {
            case RlsTableTier.StrictTenant:
                return isWrite
                    ? $"({bypass}) OR (@TenantId = {curTid})"
                    : $"({bypass}) OR (@TenantId = {curTid}) OR {allowedMatch}";

            case RlsTableTier.HybridStrict:
            {
                var parts = new List<string> { $"({bypass})", $"(@TenantId = {curTid})" };
                if (!isWrite)
                {
                    parts.Add(allowedMatch);
                }
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    parts.Add($"(@TenantId = {homeTid})");
                }
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {isPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var parts = new List<string> { $"({bypass})", $"(@TenantId = {curTid})" };
                if (!isWrite)
                {
                    parts.Add(allowedMatch);
                }
                parts.Add(table.Spec.AllowPlatformScope ? $"({isPlat})" : $"(@TenantId IS NULL AND {isPlat})");
                if (!isWrite)
                {
                    parts.Add(
                        !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName)
                            ? "(@TenantId IS NULL AND @GlobalFlag = 1)"
                            : "(@TenantId IS NULL)"
                    );
                    if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                    {
                        parts.Add(
                            FormatSqlServerPublicReadClause("@PublicReadVal", table.Spec.PublicReadIntValue)
                        );
                    }
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var parts = new List<string> { $"({bypass})", $"(@TenantId = {curTid})" };
                if (!isWrite)
                {
                    parts.Add(allowedMatch);
                }
                parts.Add($"(@TenantId = CAST('{EmptyGuidLiteral}' AS uniqueidentifier) AND {isPlat})");
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {isPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var parts = new List<string> { $"({bypass})", $"(@TenantId = {curTid})" };
                if (!isWrite)
                {
                    parts.Add(allowedMatch);
                }
                parts.Add($"(@TenantId = {homeTid})");
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {isPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.ChildParentScoped:
            {
                var clauses = new List<string> { $"({bypass})" };

                if (!isWrite && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    clauses.Add(
                        FormatSqlServerPublicReadClause("@PublicReadVal", table.Spec.PublicReadIntValue)
                    );
                }

                clauses.Add(
                    BuildSqlServerParentExistsClause(
                        table.ParentChain,
                        "@FkKey",
                        isWrite,
                        table.Spec.InheritParentGlobalRead
                    )
                );

                if (table.SecondaryParentHop is not null)
                {
                    clauses.Add(
                        BuildSqlServerParentExistsClause(
                            [table.SecondaryParentHop],
                            "@SecFkKey",
                            isWrite,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    clauses.Add($"({isPlat})");
                }

                return string.Join(" OR ", clauses);
            }

            case RlsTableTier.PlatformOnly:
                return $"({bypass}) OR ({isPlat})";

            case RlsTableTier.PlatformGlobalWriteFenced:
                return isWrite ? $"({bypass}) OR ({isPlat})" : "1 = 1";

            case RlsTableTier.OutboxWriteAppend:
                return op == SqlServerPredicateOp.Insert
                    ? $"({bypass}) OR ({isPlat}) OR ({curTid} IS NOT NULL)"
                    : $"({bypass}) OR ({isPlat})";

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' is not supported for SQL Server predicates."
                );
        }
    }

    private static string BuildSqlServerParentExistsClause(
        IReadOnlyList<ResolvedRlsParentHop> chain,
        string fkParamName,
        bool isWrite,
        bool inheritParentGlobalRead
    )
    {
        var sb = new StringBuilder();
        var first = chain[0];
        if (first.IsFkColumnNullable)
        {
            sb.Append('(');
            sb.Append(fkParamName);
            sb.Append(" IS NOT NULL AND ");
        }

        sb.Append("EXISTS (SELECT 1 FROM ");
        sb.Append(QuoteSqlServer(first.ParentSchema));
        sb.Append('.');
        sb.Append(QuoteSqlServer(first.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            sb.Append(" INNER JOIN ");
            sb.Append(QuoteSqlServer(hop.ParentSchema));
            sb.Append('.');
            sb.Append(QuoteSqlServer(hop.ParentTableName));
            sb.Append($" p{i} ON p{i}.");
            sb.Append(QuoteSqlServer(hop.ParentKeyColumnName));
            sb.Append($" = p{i - 1}.");
            sb.Append(QuoteSqlServer(hop.FkColumnName));
        }

        var root = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootCol = $"{rootAlias}.{QuoteSqlServer(root.ParentTenantColumnName!)}";

        const string curTid = "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_tenant_id'))";
        const string homeTid = "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_home_tenant_id'))";
        const string isPlat = "CONVERT(nvarchar(10), SESSION_CONTEXT(N'scripe_is_platform_scope')) = N'true'";

        var rootClauses = new List<string> { $"({rootCol} = {curTid})" };
        if (!isWrite)
        {
            rootClauses.Add(
                $"EXISTS (SELECT 1 FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'scripe_allowed_tenant_ids') AS nvarchar(max)), N',') s WHERE TRY_CONVERT(uniqueidentifier, LTRIM(RTRIM(s.[value]))) = {rootCol})"
            );
        }

        if (root.ParentAllowSovereignHomeTenant)
        {
            rootClauses.Add($"({rootCol} = {homeTid})");
        }

        if (
            root.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            rootClauses.Add(
                !string.IsNullOrWhiteSpace(root.ParentGlobalFlagColumnName)
                    ? $"({rootCol} IS NULL AND {rootAlias}.{QuoteSqlServer(root.ParentGlobalFlagColumnName)} = 1)"
                    : $"({rootCol} IS NULL)"
            );
        }

        if (!isWrite && inheritParentGlobalRead)
        {
            for (var i = 0; i < chain.Count; i++)
            {
                var hop = chain[i];
                if (!string.IsNullOrWhiteSpace(hop.ParentPublicReadColumnName))
                {
                    rootClauses.Add(
                        FormatSqlServerPublicReadClause(
                            $"p{i}.{QuoteSqlServer(hop.ParentPublicReadColumnName)}",
                            hop.ParentPublicReadIntValue
                        )
                    );
                }
            }
        }

        if (root.ParentTenantColumnNullable)
        {
            rootClauses.Add($"({rootCol} IS NULL AND {isPlat})");
        }

        sb.Append(" WHERE p0.");
        sb.Append(QuoteSqlServer(first.ParentKeyColumnName));
        sb.Append(" = ");
        sb.Append(fkParamName);
        sb.Append(" AND (");
        sb.Append(string.Join(" OR ", rootClauses));
        sb.Append("))");

        if (first.IsFkColumnNullable)
        {
            sb.Append(')');
        }

        return sb.ToString();
    }

    private static string WrapSqlServerTvfIfDependenciesExist(
        ResolvedRlsTableSpec table,
        string createOrAlterTvfSql
    )
    {
        if (table.Spec.Tier != RlsTableTier.ChildParentScoped)
        {
            return createOrAlterTvfSql;
        }

        var parentChecks = table
            .ParentChain.Select(h =>
                $"OBJECT_ID(N'{EscapeSqlLiteral($"{QuoteSqlServer(h.ParentSchema)}.{QuoteSqlServer(h.ParentTableName)}")}', N'U') IS NOT NULL"
            )
            .ToList();

        if (table.SecondaryParentHop is not null)
        {
            var s = table.SecondaryParentHop;
            parentChecks.Add(
                $"OBJECT_ID(N'{EscapeSqlLiteral($"{QuoteSqlServer(s.ParentSchema)}.{QuoteSqlServer(s.ParentTableName)}")}', N'U') IS NOT NULL"
            );
        }

        return $"""
            IF {string.Join(" AND ", parentChecks)}
            BEGIN
                EXEC(N'{EscapeSqlLiteral(createOrAlterTvfSql)}');
            END;
            """;
    }

    private static string NormalizeSqlServerParamType(string? storeType)
    {
        if (string.IsNullOrWhiteSpace(storeType))
            return "uniqueidentifier";

        var trimmed = storeType.Trim().ToLowerInvariant();
        if (
            trimmed.StartsWith("uniqueidentifier", StringComparison.Ordinal)
            || trimmed.StartsWith("uuid", StringComparison.Ordinal)
            || trimmed.StartsWith("raw", StringComparison.Ordinal)
        )
        {
            return "uniqueidentifier";
        }

        if (
            trimmed.StartsWith("nvarchar", StringComparison.Ordinal)
            || trimmed.StartsWith("varchar", StringComparison.Ordinal)
            || trimmed.StartsWith("nchar", StringComparison.Ordinal)
            || trimmed.StartsWith("char", StringComparison.Ordinal)
        )
        {
            return trimmed;
        }

        if (trimmed is "int" or "bigint" or "smallint" or "tinyint" or "bit")
        {
            return trimmed;
        }

        if (trimmed is "boolean" or "bool")
        {
            return "bit";
        }

        if (trimmed is "integer")
        {
            return "int";
        }

        return "uniqueidentifier";
    }

    private static IReadOnlyList<RlsDdlStatement> BuildSqlServerDevRoleSetupSql(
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

        var sql = $"""
            IF SUSER_ID(N'{EscapeSqlLiteral(appRoleName)}') IS NULL
                CREATE LOGIN {QuoteSqlServer(appRoleName)} WITH PASSWORD = N'{effectiveAppPwd}', CHECK_POLICY = OFF;
            IF SUSER_ID(N'{EscapeSqlLiteral(migratorRoleName)}') IS NULL
                CREATE LOGIN {QuoteSqlServer(migratorRoleName)} WITH PASSWORD = N'{effectiveMigratorPwd}', CHECK_POLICY = OFF;

            IF DATABASE_PRINCIPAL_ID(N'{EscapeSqlLiteral(appRoleName)}') IS NULL
                CREATE USER {QuoteSqlServer(appRoleName)} FOR LOGIN {QuoteSqlServer(appRoleName)};
            IF DATABASE_PRINCIPAL_ID(N'{EscapeSqlLiteral(migratorRoleName)}') IS NULL
                CREATE USER {QuoteSqlServer(migratorRoleName)} FOR LOGIN {QuoteSqlServer(migratorRoleName)};

            ALTER ROLE [db_datareader] ADD MEMBER {QuoteSqlServer(appRoleName)};
            ALTER ROLE [db_datawriter] ADD MEMBER {QuoteSqlServer(appRoleName)};
            ALTER ROLE [db_owner] ADD MEMBER {QuoteSqlServer(migratorRoleName)};

            IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
                DENY SELECT, INSERT, UPDATE, DELETE ON [dbo].[__EFMigrationsHistory] TO {QuoteSqlServer(appRoleName)};
            """;

        return
        [
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{migratorRoleName}, {appRoleName}",
                Description: $"Create non-sysadmin '{appRoleName}' (db_datareader/db_datawriter) and '{migratorRoleName}' (db_owner) SQL Server logins/users",
                Sql: sql
            ),
        ];
    }
}
