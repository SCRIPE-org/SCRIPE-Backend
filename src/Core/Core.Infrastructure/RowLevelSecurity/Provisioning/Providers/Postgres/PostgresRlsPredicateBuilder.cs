using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;

/// <summary>
/// Builds PostgreSQL row-level security read, insert, and update/delete SQL predicates
/// for all SCRIPE <see cref="RlsTableTier"/> classifications.
/// </summary>
internal static class PostgresRlsPredicateBuilder
{
    private const string Bypass = "(SELECT \"core\".rls_is_bypass())";
    private const string CurTid = "(SELECT \"core\".rls_current_tenant_id())";
    private const string HomeTid = "(SELECT \"core\".rls_home_tenant_id())";
    private const string AllowedTids =
        "COALESCE((SELECT \"core\".rls_allowed_tenant_ids()), ARRAY[]::pg_catalog.uuid[])";
    private const string IsPlat = "(SELECT \"core\".rls_is_platform_scope())";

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
                var col = RlsDdlIdentifierHelper.QuotePg(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readPred = $"{Bypass} OR ({col} = {CurTid} OR {col} = ANY({AllowedTids}))";
                var writePred = $"{Bypass} OR ({col} = {CurTid})";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.HybridStrict:
            {
                var col = RlsDdlIdentifierHelper.QuotePg(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readTenantParts = new List<string>
                {
                    $"{col} = {CurTid}",
                    $"{col} = ANY({AllowedTids})",
                };
                var writeTenantParts = new List<string> { $"{col} = {CurTid}" };
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    readTenantParts.Add($"{col} = {HomeTid}");
                    writeTenantParts.Add($"{col} = {HomeTid}");
                }

                var readClauses = new List<string>
                {
                    Bypass,
                    $"({string.Join(" OR ", readTenantParts)})",
                };
                var writeClauses = new List<string>
                {
                    Bypass,
                    $"({string.Join(" OR ", writeTenantParts)})",
                };
                if (table.IsTenantColumnNullable)
                {
                    readClauses.Add($"({col} IS NULL AND {IsPlat})");
                    writeClauses.Add($"({col} IS NULL AND {IsPlat})");
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var col = RlsDdlIdentifierHelper.QuotePg(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readTenantMatch = $"({col} = {CurTid} OR {col} = ANY({AllowedTids}))";
                var writeTenantMatch = $"({col} = {CurTid})";
                var platformNull = $"({col} IS NULL AND {IsPlat})";

                var globalRead = !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName)
                    ? $"({col} IS NULL AND {RlsDdlIdentifierHelper.QuotePg(table.GlobalFlagColumnName)} = TRUE)"
                    : $"({col} IS NULL)";

                var readClauses = new List<string> { Bypass, readTenantMatch, globalRead };
                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readClauses.Add(
                        FormatPublicReadClause(
                            RlsDdlIdentifierHelper.QuotePg(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                readClauses.Add(table.Spec.AllowPlatformScope ? IsPlat : platformNull);

                var writeClauses = new List<string>
                {
                    Bypass,
                    writeTenantMatch,
                    table.Spec.AllowPlatformScope ? IsPlat : platformNull,
                };

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var col = RlsDdlIdentifierHelper.QuotePg(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readTenantMatch = $"({col} = {CurTid} OR {col} = ANY({AllowedTids}))";
                var writeTenantMatch = $"({col} = {CurTid})";
                var emptyGuidPlat =
                    $"({col} = '{RlsDdlIdentifierHelper.EmptyGuidLiteral}'::pg_catalog.uuid AND {IsPlat})";
                var nullablePlat = table.IsTenantColumnNullable
                    ? $" OR ({col} IS NULL AND {IsPlat})"
                    : string.Empty;

                var readPred = $"{Bypass} OR {readTenantMatch} OR {emptyGuidPlat}{nullablePlat}";
                var writePred = $"{Bypass} OR {writeTenantMatch} OR {emptyGuidPlat}{nullablePlat}";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var col = RlsDdlIdentifierHelper.QuotePg(
                    RlsDdlIdentifierHelper.RequireTenantColumn(table)
                );
                var readTenantMatch =
                    $"({col} = {CurTid} OR {col} = ANY({AllowedTids}) OR {col} = {HomeTid})";
                var writeTenantMatch = $"({col} = {CurTid} OR {col} = {HomeTid})";
                var nullablePlat = table.IsTenantColumnNullable
                    ? $" OR ({col} IS NULL AND {IsPlat})"
                    : string.Empty;

                var readPred = $"{Bypass} OR {readTenantMatch}{nullablePlat}";
                var writePred = $"{Bypass} OR {writeTenantMatch}{nullablePlat}";
                return (readPred, writePred, writePred);
            }

            case RlsTableTier.ChildParentScoped:
            {
                var readClauses = new List<string> { Bypass };
                var writeClauses = new List<string> { Bypass };

                if (!string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    readClauses.Add(
                        FormatPublicReadClause(
                            RlsDdlIdentifierHelper.QuotePg(table.PublicReadColumnName),
                            table.Spec.PublicReadIntValue
                        )
                    );
                }

                readClauses.Add(BuildParentExistsClause(table, table.ParentChain, isWrite: false));
                writeClauses.Add(BuildParentExistsClause(table, table.ParentChain, isWrite: true));

                if (table.SecondaryParentHop is not null)
                {
                    readClauses.Add(
                        BuildParentExistsClause(table, [table.SecondaryParentHop], isWrite: false)
                    );
                    writeClauses.Add(
                        BuildParentExistsClause(table, [table.SecondaryParentHop], isWrite: true)
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    readClauses.Add(IsPlat);
                    writeClauses.Add(IsPlat);
                }

                var writePred = string.Join(" OR ", writeClauses);
                return (string.Join(" OR ", readClauses), writePred, writePred);
            }

            case RlsTableTier.PlatformOnly:
            {
                var platOnly = $"{Bypass} OR {IsPlat}";
                return (platOnly, platOnly, platOnly);
            }

            case RlsTableTier.PlatformGlobalWriteFenced:
            {
                var platWrite = $"{Bypass} OR {IsPlat}";
                return ("true", platWrite, platWrite);
            }

            case RlsTableTier.OutboxWriteAppend:
            {
                var platOnly = $"{Bypass} OR {IsPlat}";
                var appendInsert = $"{Bypass} OR {IsPlat} OR ({CurTid} IS NOT NULL)";
                return (platOnly, appendInsert, platOnly);
            }

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' on '{table.Spec.EntityClrName}' cannot generate table predicates."
                );
        }
    }

    private static string FormatPublicReadClause(string colExpr, int? intValue) =>
        intValue.HasValue ? $"({colExpr} = {intValue.Value})" : $"({colExpr} = TRUE)";

    private static string BuildParentExistsClause(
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

        var outerTableRef =
            $"{RlsDdlIdentifierHelper.QuotePg(childTable.Schema)}.{RlsDdlIdentifierHelper.QuotePg(childTable.TableName)}";
        var firstHop = chain[0];
        var outerFkRef = $"{outerTableRef}.{RlsDdlIdentifierHelper.QuotePg(firstHop.FkColumnName)}";
        var sb = new StringBuilder();
        if (firstHop.IsFkColumnNullable)
        {
            sb.Append('(');
            sb.Append(outerFkRef);
            sb.Append(" IS NOT NULL AND ");
        }

        sb.Append("EXISTS (SELECT 1 FROM ");
        sb.Append(RlsDdlIdentifierHelper.QuotePg(firstHop.ParentSchema));
        sb.Append('.');
        sb.Append(RlsDdlIdentifierHelper.QuotePg(firstHop.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            sb.Append(" INNER JOIN ");
            sb.Append(RlsDdlIdentifierHelper.QuotePg(hop.ParentSchema));
            sb.Append('.');
            sb.Append(RlsDdlIdentifierHelper.QuotePg(hop.ParentTableName));
            sb.Append($" p{i} ON p{i}.");
            sb.Append(RlsDdlIdentifierHelper.QuotePg(hop.ParentKeyColumnName));
            sb.Append($" = p{i - 1}.");
            sb.Append(RlsDdlIdentifierHelper.QuotePg(hop.FkColumnName));
        }

        var rootHop = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootPredicate = BuildParentRootPredicate(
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
                        FormatPublicReadClause(
                            $"p{i}.{RlsDdlIdentifierHelper.QuotePg(hop.ParentPublicReadColumnName)}",
                            hop.ParentPublicReadIntValue
                        )
                    );
                }
            }
        }

        parentPredicates.Add(rootPredicate);

        sb.Append(" WHERE p0.");
        sb.Append(RlsDdlIdentifierHelper.QuotePg(firstHop.ParentKeyColumnName));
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

    private static string BuildParentRootPredicate(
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

        var col = $"{alias}.{RlsDdlIdentifierHelper.QuotePg(rootHop.ParentTenantColumnName)}";
        var parts = new List<string> { $"{col} = {CurTid}" };
        if (!isWrite)
        {
            parts.Add($"{col} = ANY({AllowedTids})");
        }

        if (rootHop.ParentAllowSovereignHomeTenant)
        {
            parts.Add($"{col} = {HomeTid}");
        }

        var clauses = new List<string> { $"({string.Join(" OR ", parts)})" };

        if (
            rootHop.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            var globalClause = !string.IsNullOrWhiteSpace(rootHop.ParentGlobalFlagColumnName)
                ? $"({col} IS NULL AND {alias}.{RlsDdlIdentifierHelper.QuotePg(rootHop.ParentGlobalFlagColumnName)} = TRUE)"
                : $"({col} IS NULL)";
            clauses.Add(globalClause);
        }

        if (rootHop.ParentTenantColumnNullable)
        {
            clauses.Add($"({col} IS NULL AND {IsPlat})");
        }

        return string.Join(" OR ", clauses);
    }
}
