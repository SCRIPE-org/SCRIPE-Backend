using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Oracle;

/// <summary>
/// Builds Oracle VPD SQL predicates using ODP.NET mixed-endian <c>RAW(16)</c> hex comparisons
/// via <c>SYS_CONTEXT('SCRIPE_RLS_CTX', ...)</c> across all SCRIPE <see cref="RlsTableTier"/> classifications.
/// </summary>
internal static class OracleRlsPredicateBuilder
{
    private const string OracleEmptyGuidRaw16Hex = "00000000000000000000000000000000";
    private const string CurTidRaw = "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX'))";
    private const string HomeTidRaw =
        "HEXTORAW(SYS_CONTEXT('SCRIPE_RLS_CTX', 'HOME_TENANT_ID_HEX'))";
    private const string IsPlat =
        "NVL(SYS_CONTEXT('SCRIPE_RLS_CTX', 'IS_PLATFORM_SCOPE'), 'false') = 'true'";

    public static (
        string ReadPredicate,
        string InsertPredicate,
        string UpdateDeletePredicate
    ) BuildPredicates(ResolvedRlsTableSpec table)
    {
        switch (table.Spec.Tier)
        {
            case RlsTableTier.StrictTenant:
            {
                var col = RlsDdlIdentifierHelper.QuoteOracle(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readPred = $"({col} = {CurTidRaw} OR {AllowedRawMatch(col)})";
                var writePred = $"({col} = {CurTidRaw})";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.HybridStrict:
            {
                var col = RlsDdlIdentifierHelper.QuoteOracle(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readParts = new List<string> { $"{col} = {CurTidRaw}", AllowedRawMatch(col) };
                var writeParts = new List<string> { $"{col} = {CurTidRaw}" };
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    readParts.Add($"{col} = {HomeTidRaw}");
                    writeParts.Add($"{col} = {HomeTidRaw}");
                }
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {IsPlat})");
                    writeParts.Add($"({col} IS NULL AND {IsPlat})");
                }
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var col = RlsDdlIdentifierHelper.QuoteOracle(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readTenantMatch = $"({col} = {CurTidRaw} OR {AllowedRawMatch(col)})";
                var writeTenantMatch = $"({col} = {CurTidRaw})";
                var platNull = $"({col} IS NULL AND {IsPlat})";
                var globalRead = !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName)
                    ? $"({col} IS NULL AND {RlsDdlIdentifierHelper.QuoteOracle(table.GlobalFlagColumnName)} = 1)"
                    : $"({col} IS NULL)";

                var readParts = new List<string> { readTenantMatch, globalRead };
                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readParts.Add(
                        FormatPublicReadClause(
                            RlsDdlIdentifierHelper.QuoteOracle(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }
                readParts.Add(table.Spec.AllowPlatformScope ? $"({IsPlat})" : platNull);

                var writeParts = new List<string>
                {
                    writeTenantMatch,
                    table.Spec.AllowPlatformScope ? $"({IsPlat})" : platNull,
                };
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var col = RlsDdlIdentifierHelper.QuoteOracle(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readParts = new List<string>
                {
                    $"{col} = {CurTidRaw}",
                    AllowedRawMatch(col),
                    $"({col} = HEXTORAW('{OracleEmptyGuidRaw16Hex}') AND {IsPlat})",
                };
                var writeParts = new List<string>
                {
                    $"{col} = {CurTidRaw}",
                    $"({col} = HEXTORAW('{OracleEmptyGuidRaw16Hex}') AND {IsPlat})",
                };
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {IsPlat})");
                    writeParts.Add($"({col} IS NULL AND {IsPlat})");
                }
                var writePred = string.Join(" OR ", writeParts);
                return (string.Join(" OR ", readParts), writePred, writePred);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var col = RlsDdlIdentifierHelper.QuoteOracle(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readParts = new List<string>
                {
                    $"{col} = {CurTidRaw}",
                    AllowedRawMatch(col),
                    $"{col} = {HomeTidRaw}",
                };
                var writeParts = new List<string>
                {
                    $"{col} = {CurTidRaw}",
                    $"{col} = {HomeTidRaw}",
                };
                if (table.IsTenantColumnNullable)
                {
                    readParts.Add($"({col} IS NULL AND {IsPlat})");
                    writeParts.Add($"({col} IS NULL AND {IsPlat})");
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
                        FormatPublicReadClause(
                            RlsDdlIdentifierHelper.QuoteOracle(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                readClauses.Add(
                    BuildParentExistsClause(
                        table,
                        table.ParentChain,
                        isWrite: false,
                        table.Spec.InheritParentGlobalRead
                    )
                );
                writeClauses.Add(
                    BuildParentExistsClause(
                        table,
                        table.ParentChain,
                        isWrite: true,
                        table.Spec.InheritParentGlobalRead
                    )
                );

                if (table.SecondaryParentHop is not null)
                {
                    readClauses.Add(
                        BuildParentExistsClause(
                            table,
                            [table.SecondaryParentHop],
                            isWrite: false,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                    writeClauses.Add(
                        BuildParentExistsClause(
                            table,
                            [table.SecondaryParentHop],
                            isWrite: true,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    readClauses.Add($"({IsPlat})");
                    writeClauses.Add($"({IsPlat})");
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformOnly:
            {
                var platOnly = $"({IsPlat})";
                return (platOnly, platOnly, platOnly);
            }

            case RlsTableTier.PlatformGlobalWriteFenced:
            {
                var platWrite = $"({IsPlat})";
                return ("1 = 1", platWrite, platWrite);
            }

            case RlsTableTier.OutboxWriteAppend:
            {
                var platOnly = $"({IsPlat})";
                var appendInsert =
                    $"({IsPlat}) OR (SYS_CONTEXT('SCRIPE_RLS_CTX', 'TENANT_ID_HEX') IS NOT NULL)";
                return (platOnly, appendInsert, platOnly);
            }

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' is not supported for Oracle VPD predicates."
                );
        }
    }

    private static string AllowedRawMatch(string colExpr) =>
        $"(SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') IS NOT NULL AND INSTR(',' || SYS_CONTEXT('SCRIPE_RLS_CTX', 'ALLOWED_TENANT_IDS_HEX') || ',', ',' || RAWTOHEX({colExpr}) || ',') > 0)";

    private static string FormatPublicReadClause(string colExpr, int? intValue) =>
        intValue.HasValue ? $"({colExpr} = {intValue.Value})" : $"({colExpr} = 1)";

    private static string BuildParentExistsClause(
        ResolvedRlsTableSpec childTable,
        IReadOnlyList<ResolvedRlsParentHop> chain,
        bool isWrite,
        bool inheritParentGlobalRead
    )
    {
        var first = chain[0];
        var outerFkRef =
            $"{RlsDdlIdentifierHelper.QuoteOracle(childTable.Schema)}.{RlsDdlIdentifierHelper.QuoteOracle(childTable.TableName)}.{RlsDdlIdentifierHelper.QuoteOracle(first.FkColumnName)}";
        var sb = new StringBuilder();
        if (first.IsFkColumnNullable)
        {
            sb.Append('(');
            sb.Append(outerFkRef);
            sb.Append(" IS NOT NULL AND ");
        }

        sb.Append("EXISTS (SELECT 1 FROM ");
        sb.Append(RlsDdlIdentifierHelper.QuoteOracle(first.ParentSchema));
        sb.Append('.');
        sb.Append(RlsDdlIdentifierHelper.QuoteOracle(first.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            sb.Append(" INNER JOIN ");
            sb.Append(RlsDdlIdentifierHelper.QuoteOracle(hop.ParentSchema));
            sb.Append('.');
            sb.Append(RlsDdlIdentifierHelper.QuoteOracle(hop.ParentTableName));
            sb.Append($" p{i} ON p{i}.");
            sb.Append(RlsDdlIdentifierHelper.QuoteOracle(hop.ParentKeyColumnName));
            sb.Append($" = p{i - 1}.");
            sb.Append(RlsDdlIdentifierHelper.QuoteOracle(hop.FkColumnName));
        }

        var root = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootCol =
            $"{rootAlias}.{RlsDdlIdentifierHelper.QuoteOracle(root.ParentTenantColumnName!)}";

        var rootClauses = new List<string> { $"{rootCol} = {CurTidRaw}" };
        if (!isWrite)
        {
            rootClauses.Add(AllowedRawMatch(rootCol));
        }

        if (root.ParentAllowSovereignHomeTenant)
        {
            rootClauses.Add($"{rootCol} = {HomeTidRaw}");
        }

        if (
            root.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            rootClauses.Add(
                !string.IsNullOrWhiteSpace(root.ParentGlobalFlagColumnName)
                    ? $"({rootCol} IS NULL AND {rootAlias}.{RlsDdlIdentifierHelper.QuoteOracle(root.ParentGlobalFlagColumnName)} = 1)"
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
                        FormatPublicReadClause(
                            $"p{i}.{RlsDdlIdentifierHelper.QuoteOracle(hop.ParentPublicReadColumnName)}",
                            hop.ParentPublicReadIntValue
                        )
                    );
                }
            }
        }

        if (root.ParentTenantColumnNullable)
        {
            rootClauses.Add($"({rootCol} IS NULL AND {IsPlat})");
        }

        sb.Append(" WHERE p0.");
        sb.Append(RlsDdlIdentifierHelper.QuoteOracle(first.ParentKeyColumnName));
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
}
