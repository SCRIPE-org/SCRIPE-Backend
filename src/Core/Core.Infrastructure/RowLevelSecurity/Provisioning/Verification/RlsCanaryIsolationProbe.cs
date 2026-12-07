using System.Data;
using System.Data.Common;
using System.Globalization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Executes live fail-closed RLS canary isolation checks against populated tenant tables or
/// rolled-back synthetic canary transactions on fresh databases.
/// </summary>
internal static class RlsCanaryIsolationProbe
{
    public static async Task<bool> HasAtLeastOneTenantRowAsync(
        DbConnection inspectConn,
        DatabaseProvider provider,
        ResolvedRlsTableSpec table,
        CancellationToken ct
    )
    {
        try
        {
            await using var tx = await inspectConn.BeginTransactionAsync(ct);

            await RlsProviderSqlAdapter.ApplyContextAsync(
                inspectConn,
                tx,
                provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: null,
                    HomeTenantId: null,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: true,
                    ElevationReason: RlsElevationReason.HealthCheck
                ),
                ct
            );

            var whereClause = BuildNonNullTenantWhere(provider, table);
            var fullTable = RlsSyntheticCanaryExecutor.QuoteFullTable(
                provider,
                table.Schema,
                table.TableName
            );
            var probeSql = provider switch
            {
                DatabaseProvider.PostgreSql =>
                    $"/* scripe_rls_ctx */ SELECT 1 FROM {fullTable}{whereClause} LIMIT 1;",
                DatabaseProvider.SqlServer =>
                    $"/* scripe_rls_ctx */ SELECT TOP 1 1 FROM {fullTable}{whereClause};",
                DatabaseProvider.Oracle =>
                    $"/* scripe_rls_ctx */ SELECT 1 FROM {fullTable}{(string.IsNullOrEmpty(whereClause) ? " WHERE ROWNUM = 1" : whereClause + " AND ROWNUM = 1")}",
                _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
            };

            await using var cmd = inspectConn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = probeSql;

            var scalar = await cmd.ExecuteScalarAsync(ct);
            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(inspectConn, provider, ct);

            return scalar is not null && scalar is not DBNull;
        }
        catch
        {
            return false;
        }
    }

    public static RlsSyntheticCanaryTarget? TryResolveSyntheticCanaryTarget(
        IModel model,
        string moduleName,
        DatabaseProvider provider,
        IReadOnlyList<ResolvedRlsTableSpec> protectedTables
    )
    {
        foreach (
            var candidateClr in new[]
            {
                typeof(CoreSequenceCounter),
                typeof(ModuleIdempotencyReceipt),
            }
        )
        {
            var matched = protectedTables.FirstOrDefault(t =>
                string.Equals(t.Spec.EntityClrName, candidateClr.Name, StringComparison.Ordinal)
            );
            if (matched is null)
            {
                continue;
            }

            var entityType = model.FindEntityType(candidateClr);
            if (entityType is null)
            {
                continue;
            }

            var storeObject = StoreObjectIdentifier.Table(matched.TableName, matched.Schema);
            var columns = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var prop in entityType.GetProperties())
            {
                var colName = prop.GetColumnName(storeObject);
                if (!string.IsNullOrWhiteSpace(colName))
                {
                    columns[prop.Name] = colName;
                }
            }

            if (columns.ContainsKey("Id") && columns.ContainsKey("TenantId"))
            {
                return new RlsSyntheticCanaryTarget(
                    ModuleName: moduleName,
                    Provider: provider,
                    Schema: matched.Schema,
                    TableName: matched.TableName,
                    IsSequenceCounter: candidateClr == typeof(CoreSequenceCounter),
                    Columns: columns
                );
            }
        }

        return null;
    }

    public static async Task<(bool Passed, string? Error)> RunFailClosedCanaryAsync(
        DatabaseProvider provider,
        string runtimeConnectionString,
        ResolvedRlsTableSpec canaryTable,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            await using var conn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                provider,
                runtimeConnectionString
            );
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                provider,
                RlsSessionContextSnapshot.Empty,
                ct
            );

            var whereClause = BuildNonNullTenantWhere(provider, canaryTable);
            var fullTable = RlsSyntheticCanaryExecutor.QuoteFullTable(
                provider,
                canaryTable.Schema,
                canaryTable.TableName
            );
            var countSql =
                provider == DatabaseProvider.Oracle
                    ? $"SELECT COUNT(*) FROM {fullTable}{whereClause}"
                    : $"SELECT COUNT(*) FROM {fullTable}{whereClause};";

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = countSql;

            var scalar = await cmd.ExecuteScalarAsync(ct);
            var rowCount = scalar is null or DBNull
                ? 0L
                : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(conn, provider, ct);

            if (rowCount != 0)
            {
                return (
                    false,
                    $"FAIL-CLOSED CANARY VIOLATION: Query against populated table '{canaryTable.Schema}.{canaryTable.TableName}' with unset RLS session context returned {rowCount} row(s) instead of 0."
                );
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Canary fail-closed probe failed against '{Schema}.{Table}'.",
                canaryTable.Schema,
                canaryTable.TableName
            );
            return (
                false,
                $"Canary isolation query failed on '{canaryTable.Schema}.{canaryTable.TableName}': {ex.Message}"
            );
        }
    }

    public static async Task<(bool Passed, string? Error)> RunRolledBackSyntheticCanaryAsync(
        RlsSyntheticCanaryTarget target,
        string runtimeConnectionString,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            await using var conn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                target.Provider,
                runtimeConnectionString
            );
            await conn.OpenAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);

            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();
            var rowId = Guid.NewGuid();

            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: tenantA,
                    HomeTenantId: tenantA,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: false,
                    ElevationReason: RlsElevationReason.None
                ),
                ct
            );

            await RlsSyntheticCanaryExecutor.InsertRowAsync(conn, tx, target, rowId, tenantA, ct);
            var ownerCount = await RlsSyntheticCanaryExecutor.CountRowAsync(
                conn,
                tx,
                target,
                rowId,
                ct
            );
            if (ownerCount != 1)
            {
                await tx.RollbackAsync(ct);
                await RlsProviderSqlAdapter.ClearContextAsync(conn, target.Provider, ct);
                return (
                    false,
                    $"Synthetic rolled-back canary on '{target.Schema}.{target.TableName}' expected 1 visible row for owner tenant, got {ownerCount}."
                );
            }

            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                RlsSessionContextSnapshot.Empty,
                ct
            );
            var emptyCount = await RlsSyntheticCanaryExecutor.CountRowAsync(
                conn,
                tx,
                target,
                rowId,
                ct
            );

            await RlsProviderSqlAdapter.ApplyContextAsync(
                conn,
                tx,
                target.Provider,
                new RlsSessionContextSnapshot(
                    EffectiveTenantId: tenantB,
                    HomeTenantId: tenantB,
                    AllowedTenantIds: Array.Empty<Guid>(),
                    IsPlatformScope: false,
                    ElevationReason: RlsElevationReason.None
                ),
                ct
            );
            var foreignCount = await RlsSyntheticCanaryExecutor.CountRowAsync(
                conn,
                tx,
                target,
                rowId,
                ct
            );

            await tx.RollbackAsync(ct);
            await RlsProviderSqlAdapter.ClearContextAsync(conn, target.Provider, ct);

            if (emptyCount != 0 || foreignCount != 0)
            {
                return (
                    false,
                    $"FAIL-CLOSED SYNTHETIC CANARY VIOLATION on '{target.Schema}.{target.TableName}': emptyContextCount={emptyCount}, foreignTenantCount={foreignCount} (expected 0/0)."
                );
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Synthetic rolled-back canary probe failed on '{Schema}.{Table}'.",
                target.Schema,
                target.TableName
            );
            return (
                false,
                $"Synthetic rolled-back canary failed on '{target.Schema}.{target.TableName}': {ex.Message}"
            );
        }
    }

    private static string BuildNonNullTenantWhere(
        DatabaseProvider provider,
        ResolvedRlsTableSpec table
    ) =>
        table.IsTenantColumnNullable && !string.IsNullOrWhiteSpace(table.TenantColumnName)
            ? $" WHERE {RlsSyntheticCanaryExecutor.QuoteCol(provider, table.TenantColumnName)} IS NOT NULL"
            : string.Empty;
}
