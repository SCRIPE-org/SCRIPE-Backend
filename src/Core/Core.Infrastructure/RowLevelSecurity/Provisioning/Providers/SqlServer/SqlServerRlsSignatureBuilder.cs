using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;

/// <summary>
/// Builds SQL Server <c>WITH SCHEMABINDING</c> inline TVF parameter signatures, store-type
/// normalizations, and parent-table existence guards.
/// </summary>
internal static class SqlServerRlsSignatureBuilder
{
    public static (string Parameters, string Arguments) BuildSignature(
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
            var pkType = NormalizeParamType(table.PrimaryKeyColumnStoreType);
            return ($"@RowKey {pkType}", RlsDdlIdentifierHelper.QuoteSqlServer(pkCol));
        }

        if (table.Spec.Tier == RlsTableTier.ChildParentScoped)
        {
            var firstHop = table.ParentChain[0];
            var fkType = NormalizeParamType(firstHop.FkColumnStoreType);
            var paramList = new List<string> { $"@FkKey {fkType}" };
            var argList = new List<string>
            {
                RlsDdlIdentifierHelper.QuoteSqlServer(firstHop.FkColumnName),
            };

            if (table.SecondaryParentHop is not null)
            {
                var secType = NormalizeParamType(table.SecondaryParentHop.FkColumnStoreType);
                paramList.Add($"@SecFkKey {secType}");
                argList.Add(
                    RlsDdlIdentifierHelper.QuoteSqlServer(table.SecondaryParentHop.FkColumnName)
                );
            }

            if (includeReadFlags && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
            {
                paramList.Add($"@PublicReadVal {ResolvePublicReadParamType(table)}");
                argList.Add(RlsDdlIdentifierHelper.QuoteSqlServer(table.PublicReadColumnName));
            }

            return (string.Join(", ", paramList), string.Join(", ", argList));
        }

        var tenantCol = RlsDdlIdentifierHelper.RequireTenantColumn(table);
        var directParams = new List<string> { "@TenantId uniqueidentifier" };
        var directArgs = new List<string> { RlsDdlIdentifierHelper.QuoteSqlServer(tenantCol) };

        if (includeReadFlags && !string.IsNullOrWhiteSpace(table.GlobalFlagColumnName))
        {
            directParams.Add("@GlobalFlag bit");
            directArgs.Add(RlsDdlIdentifierHelper.QuoteSqlServer(table.GlobalFlagColumnName));
        }

        if (includeReadFlags && !string.IsNullOrWhiteSpace(table.PublicReadColumnName))
        {
            directParams.Add($"@PublicReadVal {ResolvePublicReadParamType(table)}");
            directArgs.Add(RlsDdlIdentifierHelper.QuoteSqlServer(table.PublicReadColumnName));
        }

        return (string.Join(", ", directParams), string.Join(", ", directArgs));
    }

    public static string WrapTvfIfDependenciesExist(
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
                $"OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral($"{RlsDdlIdentifierHelper.QuoteSqlServer(h.ParentSchema)}.{RlsDdlIdentifierHelper.QuoteSqlServer(h.ParentTableName)}")}', N'U') IS NOT NULL"
            )
            .ToList();

        if (table.SecondaryParentHop is not null)
        {
            var s = table.SecondaryParentHop;
            parentChecks.Add(
                $"OBJECT_ID(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral($"{RlsDdlIdentifierHelper.QuoteSqlServer(s.ParentSchema)}.{RlsDdlIdentifierHelper.QuoteSqlServer(s.ParentTableName)}")}', N'U') IS NOT NULL"
            );
        }

        return $"""
            IF {string.Join(" AND ", parentChecks)}
            BEGIN
                EXEC(N'{RlsDdlIdentifierHelper.EscapeSqlLiteral(createOrAlterTvfSql)}');
            END;
            """;
    }

    private static string ResolvePublicReadParamType(ResolvedRlsTableSpec table)
    {
        if (!string.IsNullOrWhiteSpace(table.PublicReadColumnStoreType))
        {
            return NormalizeParamType(table.PublicReadColumnStoreType);
        }

        return table.Spec.PublicReadIntValue.HasValue ? "int" : "bit";
    }

    private static string NormalizeParamType(string? storeType)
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
            return trimmed;

        if (trimmed is "boolean" or "bool")
            return "bit";

        if (trimmed is "integer")
            return "int";

        return "uniqueidentifier";
    }
}
