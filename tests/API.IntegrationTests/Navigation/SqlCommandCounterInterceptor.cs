using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace API.IntegrationTests.Navigation;

public sealed class SqlCommandCounterInterceptor : DbCommandInterceptor
{
    private long _commandCount;
    private long _entitlementsCommandCount;
    private long _featureFlagCommandCount;
    private long _navigationMetadataCommandCount;
    private readonly ConcurrentQueue<string> _capturedCommands = new();

    public long CommandCount => Interlocked.Read(ref _commandCount);

    public long EntitlementsCommandCount => Interlocked.Read(ref _entitlementsCommandCount);

    public long FeatureFlagCommandCount => Interlocked.Read(ref _featureFlagCommandCount);

    public long NavigationMetadataCommandCount =>
        Interlocked.Read(ref _navigationMetadataCommandCount);

    public IReadOnlyCollection<string> CapturedCommands => _capturedCommands;

    public void Reset()
    {
        Interlocked.Exchange(ref _commandCount, 0);
        Interlocked.Exchange(ref _entitlementsCommandCount, 0);
        Interlocked.Exchange(ref _featureFlagCommandCount, 0);
        Interlocked.Exchange(ref _navigationMetadataCommandCount, 0);
        while (_capturedCommands.TryDequeue(out _)) { }
    }

    private void Record(DbCommand command, CommandEventData eventData)
    {
        Interlocked.Increment(ref _commandCount);

        var contextName = eventData.Context?.GetType().Name ?? string.Empty;
        var sql = command.CommandText ?? string.Empty;
        _capturedCommands.Enqueue($"{contextName}: {sql}");

        if (
            contextName.Contains("Entitlements", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("entitlements.", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("tenant_features", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("tenant_subscriptions", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("edition_features", StringComparison.OrdinalIgnoreCase)
        )
        {
            Interlocked.Increment(ref _entitlementsCommandCount);
        }

        if (
            sql.Contains("entitlements.features", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("edition_features", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("tenant_feature_overrides", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("tenant_plan_features", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("FROM \"Features\"", StringComparison.Ordinal)
        )
        {
            Interlocked.Increment(ref _featureFlagCommandCount);
        }

        if (
            sql.Contains("menu_items", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("MenuItems", StringComparison.Ordinal)
            || sql.Contains("role_menu_items", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("RoleMenuItems", StringComparison.Ordinal)
            || sql.Contains("tenant_menu_overrides", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("TenantMenuOverrides", StringComparison.Ordinal)
            || sql.Contains("workspaces", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("Workspaces", StringComparison.Ordinal)
            || sql.Contains("admin_workspace_pins", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("AdminWorkspacePins", StringComparison.Ordinal)
        )
        {
            Interlocked.Increment(ref _navigationMetadataCommandCount);
        }
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result
    )
    {
        Record(command, eventData);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        Record(command, eventData);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result
    )
    {
        Record(command, eventData);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default
    )
    {
        Record(command, eventData);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result
    )
    {
        Record(command, eventData);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        Record(command, eventData);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}
