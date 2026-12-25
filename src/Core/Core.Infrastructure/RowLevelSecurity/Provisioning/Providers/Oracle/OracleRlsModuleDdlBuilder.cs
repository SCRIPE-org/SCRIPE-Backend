using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Oracle;

/// <summary>
/// Builds per-module Oracle VPD (<c>DBMS_RLS</c>) policy functions and <c>CONTEXT_SENSITIVE</c>
/// policy registration blocks adhering strictly to Oracle's 30-character identifier ceiling.
/// </summary>
internal static class OracleRlsModuleDdlBuilder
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

            AppendTableStatements(statements, moduleName, table, mode);
        }

        return statements;
    }

    private static void AppendTableStatements(
        List<RlsDdlStatement> statements,
        string moduleName,
        ResolvedRlsTableSpec table,
        RlsEnforcementMode mode
    )
    {
        var schemaLit = RlsDdlIdentifierHelper.EscapeSqlLiteral(
            RlsDdlIdentifierHelper.ValidateIdentifier(table.Schema, nameof(table.Schema))
        );
        var tableLit = RlsDdlIdentifierHelper.EscapeSqlLiteral(
            RlsDdlIdentifierHelper.ValidateIdentifier(table.TableName, nameof(table.TableName))
        );
        var hash8 = RlsDdlIdentifierHelper.ComputeDeterministicHash8(
            $"{table.Schema}.{table.TableName}"
        );

        var combinedPolicy = $"RLS_P_{hash8}";
        var readPolicy = $"RLS_PR_{hash8}";
        var insertPolicy = $"RLS_PI_{hash8}";
        var writePolicy = $"RLS_PW_{hash8}";
        var auditPolicy = $"RLS_PA_{hash8}";
        var combinedFunc = $"F_RLS_{hash8}";
        var readFunc = $"F_RLR_{hash8}";
        var insertFunc = $"F_RLI_{hash8}";
        var writeFunc = $"F_RLW_{hash8}";
        var auditFunc = $"F_RLA_{hash8}";
        string[] allPolicies = [combinedPolicy, readPolicy, insertPolicy, writePolicy, auditPolicy];

        if (mode == RlsEnforcementMode.Off)
        {
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: $"{schemaLit}.{tableLit}",
                    Description: $"Drop Oracle VPD policies on {schemaLit}.{tableLit}",
                    Sql: BuildDropPoliciesBlock(schemaLit, tableLit, allPolicies)
                )
            );
            return;
        }

        if (mode == RlsEnforcementMode.Audit)
        {
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: auditFunc,
                    Description: $"Create audit-mode Oracle VPD function {auditFunc} for {schemaLit}.{tableLit}",
                    Sql: BuildPolicyFunction(auditFunc, "1 = 1", isAuditAllowAll: true)
                )
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "SecurityPolicy",
                    TargetObject: $"{schemaLit}.{tableLit} ({auditPolicy})",
                    Description: $"Attach audit-mode Oracle VPD policy {auditPolicy} on {schemaLit}.{tableLit}",
                    Sql: BuildSplitPolicyBlock(
                        schemaLit,
                        tableLit,
                        allPolicies,
                        [(auditPolicy, auditFunc, "SELECT,INSERT,UPDATE,DELETE", true)]
                    )
                )
            );
            return;
        }

        var (readPred, insertPred, updateDeletePred) = OracleRlsPredicateBuilder.BuildPredicates(
            table
        );
        var hasDistinctInsert = !string.Equals(
            insertPred,
            updateDeletePred,
            StringComparison.Ordinal
        );
        var splitReadWrite =
            hasDistinctInsert
            || !string.Equals(readPred, updateDeletePred, StringComparison.Ordinal);

        if (!splitReadWrite)
        {
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: combinedFunc,
                    Description: $"Create Oracle VPD policy function {combinedFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier}, {moduleName})",
                    Sql: BuildPolicyFunction(combinedFunc, readPred)
                )
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "SecurityPolicy",
                    TargetObject: $"{schemaLit}.{tableLit} ({combinedPolicy})",
                    Description: $"Attach Oracle VPD policy {combinedPolicy} (SELECT,INSERT,UPDATE,DELETE, update_check => TRUE, CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                    Sql: BuildSplitPolicyBlock(
                        schemaLit,
                        tableLit,
                        allPolicies,
                        [(combinedPolicy, combinedFunc, "SELECT,INSERT,UPDATE,DELETE", true)]
                    )
                )
            );
            return;
        }

        statements.Add(
            new RlsDdlStatement(
                Category: "TablePolicy",
                TargetObject: readFunc,
                Description: $"Create Oracle VPD SELECT policy function {readFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                Sql: BuildPolicyFunction(readFunc, readPred)
            )
        );

        if (!hasDistinctInsert)
        {
            statements.Add(
                new RlsDdlStatement(
                    Category: "TablePolicy",
                    TargetObject: writeFunc,
                    Description: $"Create Oracle VPD DML policy function {writeFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                    Sql: BuildPolicyFunction(writeFunc, updateDeletePred)
                )
            );
            statements.Add(
                new RlsDdlStatement(
                    Category: "SecurityPolicy",
                    TargetObject: $"{schemaLit}.{tableLit} ({readPolicy}, {writePolicy})",
                    Description: $"Attach split Oracle VPD SELECT ({readPolicy}) and DML ({writePolicy}) policies (CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                    Sql: BuildSplitPolicyBlock(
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
            return;
        }

        statements.Add(
            new RlsDdlStatement(
                Category: "TablePolicy",
                TargetObject: insertFunc,
                Description: $"Create Oracle VPD INSERT policy function {insertFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                Sql: BuildPolicyFunction(insertFunc, insertPred)
            )
        );
        statements.Add(
            new RlsDdlStatement(
                Category: "TablePolicy",
                TargetObject: writeFunc,
                Description: $"Create Oracle VPD UPDATE/DELETE policy function {writeFunc} for {schemaLit}.{tableLit} ({table.Spec.Tier})",
                Sql: BuildPolicyFunction(writeFunc, updateDeletePred)
            )
        );
        statements.Add(
            new RlsDdlStatement(
                Category: "SecurityPolicy",
                TargetObject: $"{schemaLit}.{tableLit} ({readPolicy}, {insertPolicy}, {writePolicy})",
                Description: $"Attach split Oracle VPD SELECT ({readPolicy}), INSERT ({insertPolicy}), and UPDATE/DELETE ({writePolicy}) policies (CONTEXT_SENSITIVE) on {schemaLit}.{tableLit}",
                Sql: BuildSplitPolicyBlock(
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

    private static string BuildPolicyFunction(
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

        var effectivePredicate =
            isAuditAllowAll || string.Equals(predicateSql, "1 = 1", StringComparison.Ordinal)
                ? "1 = 1"
                : $"(NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'RLS_BYPASS'), 'false') = 'true' OR ({predicateSql}))";

        var escapedPredicate = RlsDdlIdentifierHelper.EscapeSqlLiteral(effectivePredicate);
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

    private static string FormatVpdObjectName(string tableLit) =>
        string.Equals(tableLit, tableLit.ToUpperInvariant(), StringComparison.Ordinal)
            ? tableLit
            : $"\"{tableLit}\"";

    private static string BuildDynamicPolicyDropCursor(
        string schemaLit,
        string tableLit,
        string vpdObjectName
    ) =>
        $"""
                FOR rec IN (
                    SELECT POLICY_NAME
                    FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = UPPER('{schemaLit}')
                      AND OBJECT_NAME = '{tableLit}'
                      AND POLICY_NAME LIKE 'RLS\_P%' ESCAPE '\'
                ) LOOP
                    BEGIN
                        DBMS_RLS.DROP_POLICY('{schemaLit}', '{vpdObjectName}', rec.POLICY_NAME);
                    EXCEPTION
                        WHEN e_no_policy THEN NULL;
                    END;
                END LOOP;
            """;

    private static string BuildDropPoliciesBlock(
        string schemaLit,
        string tableLit,
        IReadOnlyList<string> policyNames
    )
    {
        _ = policyNames;
        var vpdObjectName = FormatVpdObjectName(tableLit);
        var dynamicDrops = BuildDynamicPolicyDropCursor(schemaLit, tableLit, vpdObjectName);

        return $"""
            DECLARE
                e_no_policy EXCEPTION;
                PRAGMA EXCEPTION_INIT(e_no_policy, -28102);
            BEGIN
            {dynamicDrops}
            END;
            """;
    }

    private static string BuildSplitPolicyBlock(
        string schemaLit,
        string tableLit,
        IReadOnlyList<string> dropPolicies,
        IReadOnlyList<(
            string PolicyName,
            string FunctionName,
            string StatementTypes,
            bool UpdateCheck
        )> policies
    )
    {
        _ = dropPolicies;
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

        var vpdObjectName = FormatVpdObjectName(tableLit);
        var dynamicDrops = BuildDynamicPolicyDropCursor(schemaLit, tableLit, vpdObjectName);

        var adds = string.Join(
            Environment.NewLine + Environment.NewLine,
            policies.Select(p =>
                $"""
                        DBMS_RLS.ADD_POLICY(
                            object_schema   => '{schemaLit}',
                            object_name     => '{vpdObjectName}',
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
                SELECT COUNT(*) INTO v_exists FROM ALL_TABLES WHERE OWNER = UPPER('{schemaLit}') AND TABLE_NAME = '{tableLit}';
                IF v_exists = 0 THEN
                    RAISE_APPLICATION_ERROR(-20404, 'SCRIPE RLS ERROR: Target Oracle table {schemaLit}.{tableLit} does not exist in ALL_TABLES (verify schema owner/casing and apply migrations first).');
                END IF;

            {dynamicDrops}

            {adds}
            END;
            """;
    }
}
