using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

public sealed partial class RlsPolicyProvisioner
{
    private const string OracleEmptyGuidRaw16Hex = "00000000000000000000000000000000";

    private static IReadOnlyList<RlsDdlStatement> BuildOracleBootstrapStatements() =>
    [
        new RlsDdlStatement(
            Category: "Bootstrap",
            TargetObject: "SCRIPE_RLS_CTX",
            Description: "Create Oracle application context SCRIPE_RLS_CTX bound to SCRIPE_RLS_PKG",
            Sql: "CREATE OR REPLACE CONTEXT SCRIPE_RLS_CTX USING SCRIPE_RLS_PKG"
        ),
        new RlsDdlStatement(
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
        new RlsDdlStatement(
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
        new RlsDdlStatement(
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

    private static IReadOnlyList<RlsDdlStatement> BuildOracleModuleStatements(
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

            var schemaLit = EscapeSqlLiteral(ValidateIdentifier(table.Schema, nameof(table.Schema)));
            var tableLit = EscapeSqlLiteral(ValidateIdentifier(table.TableName, nameof(table.TableName)));
            var hash8 = ComputeDeterministicHash8($"{table.Schema}.{table.TableName}");

            // Strictly <= 30-character deterministic Oracle identifiers
            var combinedPolicy = $"RLS_P_{hash8}";   // 14 chars
            var readPolicy = $"RLS_PR_{hash8}";      // 15 chars
            var insertPolicy = $"RLS_PI_{hash8}";    // 15 chars
            var writePolicy = $"RLS_PW_{hash8}";     // 15 chars
            var auditPolicy = $"RLS_PA_{hash8}";     // 15 chars
            var combinedFunc = $"F_RLS_{hash8}";     // 14 chars
            var readFunc = $"F_RLR_{hash8}";         // 14 chars
            var insertFunc = $"F_RLI_{hash8}";       // 14 chars
            var writeFunc = $"F_RLW_{hash8}";        // 14 chars
            var auditFunc = $"F_RLA_{hash8}";        // 14 chars
            string[] allPolicies = [combinedPolicy, readPolicy, insertPolicy, writePolicy, auditPolicy];

            if (mode == RlsEnforcementMode.Off)
            {
                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: $"{schemaLit}.{tableLit}",
                        Description: $"Drop Oracle VPD policies on {schemaLit}.{tableLit}",
                        Sql: BuildOracleDropPoliciesBlock(schemaLit, tableLit, allPolicies)
                    )
                );
                continue;
            }

            if (mode == RlsEnforcementMode.Audit)
            {
                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: auditFunc,
                        Description: $"Create audit-mode Oracle VPD function {auditFunc} for {schemaLit}.{tableLit}",
                        Sql: BuildOraclePolicyFunction(auditFunc, "1 = 1", isAuditAllowAll: true)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "SecurityPolicy",
                        TargetObject: $"{schemaLit}.{tableLit} ({auditPolicy})",
                        Description: $"Attach audit-mode Oracle VPD policy {auditPolicy} on {schemaLit}.{tableLit}",
                        Sql: BuildOracleAddPolicyBlock(
                            schemaLit,
                            tableLit,
                            auditPolicy,
                            auditFunc,
                            "SELECT,INSERT,UPDATE,DELETE",
                            dropPolicies: allPolicies
                        )
                    )
                );
                continue;
            }

            var (readPred, insertPred, updateDeletePred) = BuildOraclePredicates(table);
            var hasDistinctInsert = !string.Equals(insertPred, updateDeletePred, StringComparison.Ordinal);
            var splitReadWrite =
                hasDistinctInsert || !string.Equals(readPred, updateDeletePred, StringComparison.Ordinal);

            if (!splitReadWrite)
            {
                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: combinedFunc,
                        Description: $"Create Oracle VPD policy function {combinedFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier}, {moduleName})",
                        Sql: BuildOraclePolicyFunction(combinedFunc, readPred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "SecurityPolicy",
                        TargetObject: $"{schemaLit}.{tableLit} ({combinedPolicy})",
                        Description: $"Attach Oracle VPD policy {combinedPolicy} (SELECT,INSERT,UPDATE,DELETE, update_check => TRUE, CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                        Sql: BuildOracleAddPolicyBlock(
                            schemaLit,
                            tableLit,
                            combinedPolicy,
                            combinedFunc,
                            "SELECT,INSERT,UPDATE,DELETE",
                            dropPolicies: allPolicies
                        )
                    )
                );
            }
            else if (!hasDistinctInsert)
            {
                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: readFunc,
                        Description: $"Create Oracle VPD SELECT policy function {readFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                        Sql: BuildOraclePolicyFunction(readFunc, readPred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: writeFunc,
                        Description: $"Create Oracle VPD DML policy function {writeFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                        Sql: BuildOraclePolicyFunction(writeFunc, updateDeletePred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "SecurityPolicy",
                        TargetObject: $"{schemaLit}.{tableLit} ({readPolicy}, {writePolicy})",
                        Description: $"Attach split Oracle VPD SELECT ({readPolicy}) and DML ({writePolicy}) policies (CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                        Sql: BuildOracleSplitPolicyBlock(
                            schemaLit,
                            tableLit,
                            allPolicies,
                            [
                                (readPolicy, readFunc, "SELECT", false),
                                (writePolicy, writeFunc, "INSERT,UPDATE,DELETE", true),
                            ]
                        )
                    )
                );
            }
            else
            {
                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: readFunc,
                        Description: $"Create Oracle VPD SELECT policy function {readFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                        Sql: BuildOraclePolicyFunction(readFunc, readPred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: insertFunc,
                        Description: $"Create Oracle VPD INSERT policy function {insertFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                        Sql: BuildOraclePolicyFunction(insertFunc, insertPred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "TablePolicy",
                        TargetObject: writeFunc,
                        Description: $"Create Oracle VPD UPDATE/DELETE policy function {writeFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                        Sql: BuildOraclePolicyFunction(writeFunc, updateDeletePred)
                    )
                );

                statements.Add(
                    new RlsDdlStatement(
                        Category: "SecurityPolicy",
                        TargetObject: $"{schemaLit}.{tableLit} ({readPolicy}, {insertPolicy}, {writePolicy})",
                        Description: $"Attach split Oracle VPD SELECT ({readPolicy}), INSERT ({insertPolicy}), and UPDATE/DELETE ({writePolicy}) policies (CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                        Sql: BuildOracleSplitPolicyBlock(
                            schemaLit,
                            tableLit,
                            allPolicies,
                            [
                                (readPolicy, readFunc, "SELECT", false),
                                (insertPolicy, insertFunc, "INSERT", true),
                                (writePolicy, writeFunc, "UPDATE,DELETE", true),
                            ]
                        )
                    )
                );
            }
        }

        return statements;
    }

    private static (string ReadPredicate, string InsertPredicate, string UpdateDeletePredicate) BuildOraclePredicates(
        ResolvedRlsTableSpec table
    )
    {
        const string curTidRaw = "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX'))";
        const string homeTidRaw = "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'HOME_TENANT_ID_HEX'))";
        const string isPlat = "NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'IS_PLATFORM_SCOPE'), 'false') = 'true'";

        static string AllowedRawMatch(string colExpr) =>
            $"(SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') IS NOT NULL AND INSTR(',' || SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') || ',', ',' || RAWTOHEX({colExpr}) || ',') > 0)";

        switch (table.Spec.Tier)
        {
            case RlsTableTier.StrictTenant:
            {
                var col = QuoteOracle(RequireTenantColumn(table));
                var readPred = $"({col} = {curTidRaw} OR {AllowedRawMatch(col)})";
                var writePred = $"({col} = {curTidRaw})";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.HybridStrict:
            {
                var col = QuoteOracle(RequireTenantColumn(table));
                var readParts = new List<string> { $"{col} = {curTidRaw}", AllowedRawMatch(col) };
                var writeParts = new List<string> { $"{col} = {curTidRaw}" };
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    readParts.Add($"{col} = {homeTidRaw}");
                    writeParts.Add($"{col} = {homeTidRaw}");
                }
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {isPlat})");
                    writeParts.Add($"({col} IS NULL AND {isPlat})");
                }
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var col = QuoteOracle(RequireTenantColumn(table));
                var readTenantMatch = $"({col} = {curTidRaw} OR {AllowedRawMatch(col)})";
                var writeTenantMatch = $"({col} = {curTidRaw})";
                var platNull = $"({col} IS NULL AND {isPlat})";
                var globalRead = !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName)
                    ? $"({col} IS NULL AND {QuoteOracle(table.GlobalFlagColumnName)} = 1)"
                    : $"({col} IS NULL)";

                var readParts = new List<string> { readTenantMatch, globalRead };
                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readParts.Add(
                        FormatOraclePublicReadClause(
                            QuoteOracle(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }
                readParts.Add(table.Spec.AllowPlatformScope ? $"({isPlat})" : platNull);

                var writeParts = new List<string>
                {
                    writeTenantMatch,
                    table.Spec.AllowPlatformScope ? $"({isPlat})" : platNull,
                };
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var col = QuoteOracle(RequireTenantColumn(table));
                var readParts = new List<string>
                {
                    $"{col} = {curTidRaw}",
                    AllowedRawMatch(col),
                    $"({col} = HEXTORAW('{OracleEmptyGuidRaw16Hex}') AND {isPlat})",
                };
                var writeParts = new List<string>
                {
                    $"{col} = {curTidRaw}",
                    $"({col} = HEXTORAW('{OracleEmptyGuidRaw16Hex}') AND {isPlat})",
                };
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {isPlat})");
                    writeParts.Add($"({col} IS NULL AND {isPlat})");
                }
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var col = QuoteOracle(RequireTenantColumn(table));
                var readParts = new List<string>
                {
                    $"{col} = {curTidRaw}",
                    AllowedRawMatch(col),
                    $"{col} = {homeTidRaw}",
                };
                var writeParts = new List<string>
                {
                    $"{col} = {curTidRaw}",
                    $"{col} = {homeTidRaw}",
                };
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {isPlat})");
                    writeParts.Add($"({col} IS NULL AND {isPlat})");
                }
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.ChildParentScoped:
            {
                var readClauses = new List<string>();
                var writeClauses = new List<string>();

                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readClauses.Add(
                        FormatOraclePublicReadClause(
                            QuoteOracle(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                readClauses.Add(
                    BuildOracleParentExistsClause(
                        table,
                        table.ParentChain,
                        isWrite: false,
                        table.Spec.InheritParentGlobalRead
                    )
                );
                writeClauses.Add(
                    BuildOracleParentExistsClause(
                        table,
                        table.ParentChain,
                        isWrite: true,
                        table.Spec.InheritParentGlobalRead
                    )
                );

                if (table.SecondaryParentHop is not null)
                {
                    readClauses.Add(
                        BuildOracleParentExistsClause(
                            table,
                            [table.SecondaryParentHop],
                            isWrite: false,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                    writeClauses.Add(
                        BuildOracleParentExistsClause(
                            table,
                            [table.SecondaryParentHop],
                            isWrite: true,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    readClauses.Add($"({isPlat})");
                    writeClauses.Add($"({isPlat})");
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformOnly:
            {
                var platOnly = $"({isPlat})";
                return (platOnly, platOnly, platOnly);
            }

            case RlsTableTier.PlatformGlobalWriteFenced:
            {
                var platWrite = $"({isPlat})";
                return ("1 = 1", platWrite, platWrite);
            }

            case RlsTableTier.OutboxWriteAppend:
            {
                var platOnly = $"({isPlat})";
                var appendInsert =
                    $"({isPlat}) OR (SYS_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX') IS NOT NULL)";
                return (platOnly, appendInsert, platOnly);
            }

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' is not supported for Oracle VPD predicates."
                );
        }
    }

    private static string FormatOraclePublicReadClause(string colExpr, int? intValue) =>
        intValue.HasValue ? $"({colExpr} = {intValue.Value})" : $"({colExpr} = 1)";

    private static string BuildOracleParentExistsClause(
        ResolvedRlsTableSpec childTable,
        IReadOnlyList<ResolvedRlsParentHop> chain,
        bool isWrite,
        bool inheritParentGlobalRead
    )
    {
        const string curTidRaw = "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX'))";
        const string homeTidRaw = "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'HOME_TENANT_ID_HEX'))";
        const string isPlat = "NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'IS_PLATFORM_SCOPE'), 'false') = 'true'";

        var first = chain[0];
        var outerFkRef =
            $"{QuoteOracle(childTable.Schema)}.{QuoteOracle(childTable.TableName)}.{QuoteOracle(first.FkColumnName)}";
        var sb = new StringBuilder();
        if (first.IsFkColumnNullable)
        {
            sb.Append('(');
            sb.Append(outerFkRef);
            sb.Append(" IS NOT NULL AND ");
        }

        sb.Append("EXISTS (SELECT 1 FROM ");
        sb.Append(QuoteOracle(first.ParentSchema));
        sb.Append('.');
        sb.Append(QuoteOracle(first.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            sb.Append(" INNER JOIN ");
            sb.Append(QuoteOracle(hop.ParentSchema));
            sb.Append('.');
            sb.Append(QuoteOracle(hop.ParentTableName));
            sb.Append($" p{i} ON p{i}.");
            sb.Append(QuoteOracle(hop.ParentKeyColumnName));
            sb.Append($" = p{i - 1}.");
            sb.Append(QuoteOracle(hop.FkColumnName));
        }

        var root = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootCol = $"{rootAlias}.{QuoteOracle(root.ParentTenantColumnName!)}";

        var rootClauses = new List<string> { $"{rootCol} = {curTidRaw}" };
        if (!isWrite)
        {
            rootClauses.Add(
                $"(SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') IS NOT NULL AND INSTR(',' || SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') || ',', ',' || RAWTOHEX({rootCol}) || ',') > 0)"
            );
        }

        if (root.ParentAllowSovereignHomeTenant)
        {
            rootClauses.Add($"{rootCol} = {homeTidRaw}");
        }

        if (
            root.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            rootClauses.Add(
                !string.IsNullOrWhiteSpace(root.ParentGlobalFlagColumnName)
                    ? $"({rootCol} IS NULL AND {rootAlias}.{QuoteOracle(root.ParentGlobalFlagColumnName)} = 1)"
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
                        FormatOraclePublicReadClause(
                            $"p{i}.{QuoteOracle(hop.ParentPublicReadColumnName)}",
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
        sb.Append(QuoteOracle(first.ParentKeyColumnName));
        sb.Append(" = ");
        sb.Append(outerFkRef);
        sb.Append(" AND (");
        sb.Append(string.Join(" OR ", rootClauses));
        sb.Append("))");

        if (first.IsFkColumnNullable)
        {
            sb.Append(')');
        }

        return sb.ToString();
    }

    private static string BuildOraclePolicyFunction(
        string functionName,
        string predicateSql,
        bool isAuditAllowAll = false
    )
    {
        if (functionName.Length > 30)
        {
            throw new InvalidOperationException(
                $"Oracle policy function name '{functionName}' exceeds the 30-character identifier limit."
            );
        }

        // Inline bypass evaluation directly into the SQL predicate via SYS_CONTEXT so DBMS_RLS.CONTEXT_SENSITIVE
        // cursor caching never returns a stale '1 = 1' predicate across pooled session transitions.
        var effectivePredicate =
            isAuditAllowAll || string.Equals(predicateSql, "1 = 1", StringComparison.Ordinal)
                ? "1 = 1"
                : $"(NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'RLS_BYPASS'), 'false') = 'true' OR ({predicateSql}))";

        var escapedPredicate = EscapeSqlLiteral(effectivePredicate);
        return $"""
            CREATE OR REPLACE FUNCTION {functionName}(
                p_schema IN VARCHAR2,
                p_object IN VARCHAR2
            ) RETURN VARCHAR2 AS
            BEGIN
                RETURN '{escapedPredicate}';
            END {functionName};
            """;
    }

    private static string BuildOracleDropPoliciesBlock(
        string schemaLit,
        string tableLit,
        IReadOnlyList<string> policyNames
    )
    {
        var drops = string.Join(
            Environment.NewLine,
            policyNames.Select(p =>
                $"    BEGIN DBMS_RLS.DROP_POLICY('{schemaLit}', '{tableLit}', '{p}'); EXCEPTION WHEN e_no_policy THEN NULL; END;"
            )
        );

        return $"""
            DECLARE
                e_no_policy EXCEPTION;
                PRAGMA EXCEPTION_INIT(e_no_policy, -28102);
            BEGIN
            {drops}
            END;
            """;
    }

    private static string BuildOracleAddPolicyBlock(
        string schemaLit,
        string tableLit,
        string policyName,
        string functionName,
        string statementTypes,
        IReadOnlyList<string> dropPolicies
    ) =>
        BuildOracleSplitPolicyBlock(
            schemaLit,
            tableLit,
            dropPolicies,
            [(policyName, functionName, statementTypes, true)]
        );

    private static string BuildOracleSplitPolicyBlock(
        string schemaLit,
        string tableLit,
        IReadOnlyList<string> dropPolicies,
        IReadOnlyList<(string PolicyName, string FunctionName, string StatementTypes, bool UpdateCheck)> policies
    )
    {
        foreach (var (polName, fnName, _, _) in policies)
        {
            if (polName.Length > 30)
            {
                throw new InvalidOperationException(
                    $"Oracle policy name '{polName}' exceeds the 30-character identifier limit."
                );
            }

            if (fnName.Length > 30)
            {
                throw new InvalidOperationException(
                    $"Oracle policy function name '{fnName}' exceeds the 30-character identifier limit."
                );
            }
        }

        var drops = string.Join(
            Environment.NewLine,
            dropPolicies.Select(p =>
                $"    BEGIN DBMS_RLS.DROP_POLICY('{schemaLit}', '{tableLit}', '{p}'); EXCEPTION WHEN e_no_policy THEN NULL; END;"
            )
        );

        var adds = string.Join(
            Environment.NewLine + Environment.NewLine,
            policies.Select(p =>
                $"""
                    DBMS_RLS.ADD_POLICY(
                        object_schema   => '{schemaLit}',
                        object_name     => '{tableLit}',
                        policy_name     => '{p.PolicyName}',
                        function_schema => USER,
                        policy_function => '{p.FunctionName}',
                        statement_types => '{p.StatementTypes}',
                        policy_type     => DBMS_RLS.CONTEXT_SENSITIVE,
                        update_check    => {(p.UpdateCheck ? "TRUE" : "FALSE")},
                        enable          => TRUE
                    );
                """
            )
        );

        return $"""
            DECLARE
                e_no_policy EXCEPTION;
                PRAGMA EXCEPTION_INIT(e_no_policy, -28102);
                v_exists NUMBER;
            BEGIN
                SELECT COUNT(*) INTO v_exists FROM ALL_TABLES WHERE OWNER = UPPER('{schemaLit}') AND TABLE_NAME = UPPER('{tableLit}');
                IF v_exists = 0 THEN
                    RAISE_APPLICATION_ERROR(-20404, 'SCRIPE RLS ERROR: Target Oracle table {schemaLit}.{tableLit} does not exist in ALL_TABLES (verify schema owner/casing and apply migrations first).');
                END IF;

            {drops}

            {adds}
            END;
            """;
    }

    private static IReadOnlyList<RlsDdlStatement> BuildOracleDevRoleSetupSql(
        string appRoleName,
        string migratorRoleName,
        string? appRolePassword,
        string? migratorRolePassword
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
            PostgresDefaultSchemas.Select(s => $"'{EscapeSqlLiteral(s.ToUpperInvariant())}'")
        );

        var sql = $"""
            DECLARE
                v_cnt NUMBER;
            BEGIN
                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{appUser}';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'CREATE USER "{appUser}" IDENTIFIED BY "{effectiveAppPwd}"';
                END IF;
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

                SELECT COUNT(*) INTO v_cnt FROM ALL_USERS WHERE USERNAME = '{migratorUser}';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'CREATE USER "{migratorUser}" IDENTIFIED BY "{effectiveMigratorPwd}"';
                END IF;
                EXECUTE IMMEDIATE 'GRANT CREATE SESSION, CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE ANY CONTEXT, CREATE PUBLIC SYNONYM TO "{migratorUser}"';
                EXECUTE IMMEDIATE 'GRANT EXECUTE ON DBMS_RLS TO "{migratorUser}"';
            END;
            """;

        return
        [
            new RlsDdlStatement(
                Category: "DevRole",
                TargetObject: $"{migratorUser}, {appUser}",
                Description: $"Create least-privilege Oracle user '{appUser}' (DML grants + SCRIPE_RLS_PKG synonym, without EXEMPT ACCESS POLICY) and '{migratorUser}'",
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
}
