using System.Data;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tenant hierarchy traversal, permission counting, and quota row-locking for <see cref="TenantRepository"/>.
/// </summary>
public partial class TenantRepository
{
    /// <summary>
    /// Retrieves all non-deleted descendant tenants whose hierarchy path begins with the supplied prefix.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> GetDescendantsAsync(
        string hierarchyPath,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.HierarchyPath.StartsWith(hierarchyPath)
                && t.HierarchyPath != hierarchyPath
            )
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts active descendant tenants beneath the specified parent tenant.
    /// </summary>
    public async Task<int> GetDescendantCountAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return 0;

        var pathPrefix = $"{tenant.HierarchyPath}{tenantId}/";
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.HierarchyPath.StartsWith(pathPrefix))
            .CountAsync(ct);
    }

    /// <summary>
    /// Retrieves descendant tenant identifiers ordered bottom-up for cascade operations.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetDescendantIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return [];

        var pathPrefix = $"{tenant.HierarchyPath}{tenantId}/";
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.HierarchyPath.StartsWith(pathPrefix))
            .OrderByDescending(t => t.HierarchyLevel)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts direct child tenants of the specified parent.
    /// </summary>
    public async Task<int> CountChildrenAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantByParentSpec(tenantId))
            .CountAsync(ct);
    }

    /// <summary>
    /// Counts tenants within the accessible scope without loading entities or related data.
    /// </summary>
    public async Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters().Where(t => !t.IsDeleted);

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        return await query.CountAsync(ct);
    }

    /// <summary>
    /// Acquires a provider-specific row-level database lock on the tenant row for quota serialization.
    /// </summary>
    public async Task LockTenantForQuotaAsync(Guid tenantId, CancellationToken ct = default)
    {
        var providerName = Context.Database.ProviderName ?? "";
        if (
            !Context.Database.IsRelational()
            || providerName.Contains("InMemory", StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        if (
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        )
        {
            // PostgreSQL advisory transaction lock works cleanly under FORCE RLS on write-fenced
            // Tenant rows and stays held until COMMIT/ROLLBACK without relaxing Tenant policies.
            await AcquirePostgresAdvisoryXactLockAsync(Context, $"tenant:quota:{tenantId:N}", ct);
            return;
        }

        if (providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            await AcquireTenantRowLockAsync(Context, tenantId, isOracle: false, ct);
        }
        else if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            await AcquireTenantRowLockAsync(Context, tenantId, isOracle: true, ct);
        }
        else
        {
            await AcquireSqlServerAppLockAsync(Context, $"tenant:quota:{tenantId:N}", ct);
        }
    }

    internal static async Task AcquireHierarchyTransactionLockAsync(
        DbContext context,
        string lockKey,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var providerName = context.Database.ProviderName ?? string.Empty;
        if (
            !context.Database.IsRelational()
            || providerName.Contains("InMemory", StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        if (
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        )
        {
            await AcquirePostgresAdvisoryXactLockAsync(context, lockKey, ct);
        }
        else if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            await AcquireSqlServerAppLockAsync(context, lockKey, ct);
        }
        else if (
            providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase) && tenantId.HasValue
        )
        {
            await AcquireTenantRowLockAsync(context, tenantId.Value, isOracle: true, ct);
        }
    }

    internal static async Task AcquirePostgresAdvisoryXactLockAsync(
        DbContext context,
        string lockKey,
        CancellationToken ct
    )
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                $"Transaction-scoped PostgreSQL advisory lock '{lockKey}' requires an active database transaction."
            );
        }

        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
            [lockKey],
            ct
        );
    }

    internal static async Task AcquireSqlServerAppLockAsync(
        DbContext context,
        string lockKey,
        CancellationToken ct
    )
    {
        var currentTx = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException(
                $"Transaction-scoped SQL Server application lock '{lockKey}' requires an active database transaction."
            );

        var connection = context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(ct);
        }

        await using var cmd = connection.CreateCommand();
        cmd.Transaction = currentTx.GetDbTransaction();
        cmd.CommandText =
            "DECLARE @rc int; EXEC @rc = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000; SELECT @rc;";
        var param = cmd.CreateParameter();
        param.ParameterName = "@res";
        param.DbType = DbType.String;
        param.Size = 255;
        param.Value = lockKey.Length <= 255 ? lockKey : lockKey[..255];
        cmd.Parameters.Add(param);

        var result = await cmd.ExecuteScalarAsync(ct);
        var returnCode = result is null or DBNull ? -999 : Convert.ToInt32(result);
        if (returnCode < 0)
        {
            throw new InvalidOperationException(
                $"Failed to acquire transaction-scoped SQL Server application lock '{lockKey}' (sp_getapplock returned {returnCode})."
            );
        }
    }

    private static async Task AcquireTenantRowLockAsync(
        DbContext context,
        Guid tenantId,
        bool isOracle,
        CancellationToken ct
    )
    {
        var entityType = context.Model.FindEntityType(typeof(Tenant))!;
        var schema = entityType.GetSchema();
        var tableName = entityType.GetTableName()!;
        var idColumn = entityType
            .FindProperty(nameof(Tenant.Id))!
            .GetColumnName(StoreObjectIdentifier.Table(tableName, schema));

        if (!isOracle)
        {
            var sql = $"SELECT \"{idColumn}\" FROM \"{tableName}\" WHERE \"{idColumn}\" = {{0}}";
            await context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
            return;
        }

        var qualifiedTable = string.IsNullOrEmpty(schema)
            ? $"\"{tableName}\""
            : $"\"{schema}\".\"{tableName}\"";
        var oracleSql =
            $"SELECT \"{idColumn}\" FROM {qualifiedTable} WHERE \"{idColumn}\" = :p0 FOR UPDATE";
        await context.Database.ExecuteSqlRawAsync(oracleSql, [tenantId], ct);
    }

    /// <summary>
    /// Retrieves identifiers of all non-deleted internal platform tenants.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.Kind == TenantKind.Internal)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }
}
