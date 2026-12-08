using System.Text;
using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;

/// <summary>
/// Builds SQL Server <c>WITH SCHEMABINDING</c> inline TVF parameter signatures, predicate bodies,
/// parent-hop <c>EXISTS</c> clauses, and dependency existence guards across all RLS table tiers.
/// </summary>
internal static class SqlServerRlsPredicateBuilder
{
    private const string Bypass =
        "CONVERT(nvarchar(10), SESSION_CONTEXT(N'scripe_rls_bypass')) = N'true'";
    private const string CurTid =
        "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_tenant_id'))";
    private const string HomeTid =
        "TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'scripe_home_tenant_id'))";
    private const string IsPlat =
        "CONVERT(nvarchar(10), SESSION_CONTEXT(N'scripe_is_platform_scope')) = N'true'";
    private const string AllowedMatch =
        "EXISTS (SELECT 1 FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'scripe_allowed_tenant_ids') AS nvarchar(max)), N',') s WHERE TRY_CONVERT(uniqueidentifier, LTRIM(RTRIM(s.[value]))) = @TenantId)";

    public static string BuildPredicateBody(ResolvedRlsTableSpec table, SqlServerPredicateOp op)
    {
        var isWrite = op != SqlServerPredicateOp.Read;

        switch (table.Spec.Tier)
        {
            case RlsTableTier.StrictTenant:
                return isWrite
                    ? $"({Bypass}) OR (@TenantId = {CurTid})"
                    : $"({Bypass}) OR (@TenantId = {CurTid}) OR {AllowedMatch}";

            case RlsTableTier.HybridStrict:
            {
                var parts = new List<string> { $"({Bypass})", $"(@TenantId = {CurTid})" };
                if (!isWrite)
                {
                    parts.Add(AllowedMatch);
                }
                if (table.Spec.AllowSovereignHomeTenant)
                {
                    parts.Add($"(@TenantId = {HomeTid})");
                }
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {IsPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.HybridGlobalInheritedRead:
            {
                var parts = new List<string> { $"({Bypass})", $"(@TenantId = {CurTid})" };
                if (!isWrite)
                {
                    parts.Add(AllowedMatch);
                }
                parts.Add(
                    table.Spec.AllowPlatformScope
                        ? $"({IsPlat})"
                        : $"(@TenantId IS NULL AND {IsPlat})"
                );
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
                            FormatPublicReadClause("@PublicReadVal", table.Spec.PublicReadIntValue)
                        );
                    }
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.PlatformInfraTenantScoped:
            {
                var parts = new List<string> { $"({Bypass})", $"(@TenantId = {CurTid})" };
                if (!isWrite)
                {
                    parts.Add(AllowedMatch);
                }
                parts.Add(
                    $"(@TenantId = CAST('{RlsDdlIdentifierHelper.EmptyGuidLiteral}' AS uniqueidentifier) AND {IsPlat})"
                );
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {IsPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.CrossTenantIdentity:
            {
                var parts = new List<string> { $"({Bypass})", $"(@TenantId = {CurTid})" };
                if (!isWrite)
                {
                    parts.Add(AllowedMatch);
                }
                parts.Add($"(@TenantId = {HomeTid})");
                if (table.IsTenantColumnNullable)
                {
                    parts.Add($"(@TenantId IS NULL AND {IsPlat})");
                }
                return string.Join(" OR ", parts);
            }

            case RlsTableTier.ChildParentScoped:
            {
                var clauses = new List<string> { $"({Bypass})" };
                if (!isWrite && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
                {
                    clauses.Add(
                        FormatPublicReadClause("@PublicReadVal", table.Spec.PublicReadIntValue)
                    );
                }

                clauses.Add(
                    BuildParentExistsClause(
                        table.ParentChain,
                        "@FkKey",
                        isWrite,
                        table.Spec.InheritParentGlobalRead
                    )
                );

                if (table.SecondaryParentHop is not null)
                {
                    clauses.Add(
                        BuildParentExistsClause(
                            [table.SecondaryParentHop],
                            "@SecFkKey",
                            isWrite,
                            table.Spec.InheritParentGlobalRead
                        )
                    );
                }

                if (table.Spec.AllowPlatformScope)
                {
                    clauses.Add($"({IsPlat})");
                }

                return string.Join(" OR ", clauses);
            }

            case RlsTableTier.PlatformOnly:
                return $"({Bypass}) OR ({IsPlat})";

            case RlsTableTier.PlatformGlobalWriteFenced:
                return isWrite ? $"({Bypass}) OR ({IsPlat})" : "1 = 1";

            case RlsTableTier.OutboxWriteAppend:
                return op == SqlServerPredicateOp.Insert
                    ? $"({Bypass}) OR ({IsPlat}) OR ({CurTid} IS NOT NULL)"
                    : $"({Bypass}) OR ({IsPlat})";

            default:
                throw new NotSupportedException(
                    $"RLS tier '{table.Spec.Tier}' is not supported for SQL Server predicates."
                );
        }
    }

    private static string FormatPublicReadClause(string expr, int? intValue) =>
        intValue.HasValue ? $"({expr} = {intValue.Value})" : $"({expr} = 1)";

    private static string BuildParentExistsClause(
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
        sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(first.ParentSchema));
        sb.Append('.');
        sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(first.ParentTableName));
        sb.Append(" p0");

        for (var i = 1; i < chain.Count; i++)
        {
            var hop = chain[i];
            sb.Append(" INNER JOIN ");
            sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(hop.ParentSchema));
            sb.Append('.');
            sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(hop.ParentTableName));
            sb.Append($" p{i} ON p{i}.");
            sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(hop.ParentKeyColumnName));
            sb.Append($" = p{i - 1}.");
            sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(hop.FkColumnName));
        }

        var root = chain[^1];
        var rootAlias = $"p{chain.Count - 1}";
        var rootCol =
            $"{rootAlias}.{RlsDdlIdentifierHelper.QuoteSqlServer(root.ParentTenantColumnName!)}";

        var rootClauses = new List<string> { $"({rootCol} = {CurTid})" };
        if (!isWrite)
        {
            rootClauses.Add(
                $"EXISTS (SELECT 1 FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'scripe_allowed_tenant_ids') AS nvarchar(max)), N',') s WHERE TRY_CONVERT(uniqueidentifier, LTRIM(RTRIM(s.[value]))) = {rootCol})"
            );
        }

        if (root.ParentAllowSovereignHomeTenant)
        {
            rootClauses.Add($"({rootCol} = {HomeTid})");
        }

        if (
            root.ParentTier == RlsTableTier.HybridGlobalInheritedRead
            && !isWrite
            && inheritParentGlobalRead
        )
        {
            rootClauses.Add(
                !string.IsNullOrWhiteSpace(root.ParentGlobalFlagColumnName)
                    ? $"({rootCol} IS NULL AND {rootAlias}.{RlsDdlIdentifierHelper.QuoteSqlServer(root.ParentGlobalFlagColumnName)} = 1)"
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
                            $"p{i}.{RlsDdlIdentifierHelper.QuoteSqlServer(hop.ParentPublicReadColumnName)}",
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
        sb.Append(RlsDdlIdentifierHelper.QuoteSqlServer(first.ParentKeyColumnName));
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
}
