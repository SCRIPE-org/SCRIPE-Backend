using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Core.Application.Abstractions;

/// <summary>
/// Tracks transaction-scoped async disposables (e.g. distributed quota leases) and post-commit
/// callbacks keyed by owning <see cref="DbContext"/> so outer transactions opened by pipeline
/// behaviors such as <c>IdempotencyBehavior</c> hold locks across commit and run post-commit
/// delivery strictly after database commit.
/// </summary>
public static class TransactionCompletionRegistry
{
    private sealed class OutcomeState
    {
        public object Gate { get; } = new();
        public List<IAsyncDisposable> Disposables { get; } = [];
        public List<Func<CancellationToken, Task>> PostCommitActions { get; } = [];
    }

    private static readonly ConditionalWeakTable<DbContext, OutcomeState> PendingByContext = new();

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="context"/> currently has an active database transaction.
    /// </summary>
    public static bool HasActiveTransaction(DbContext? context) =>
        context?.Database.CurrentTransaction is not null;

    /// <summary>
    /// Enlists <paramref name="resource"/> for disposal after <paramref name="context"/>'s active
    /// transaction commits or rolls back. Returns <see langword="false"/> when no transaction is active.
    /// </summary>
    public static bool TryDeferDisposal(DbContext? context, IAsyncDisposable resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (context?.Database.CurrentTransaction is null)
        {
            return false;
        }

        var state = PendingByContext.GetOrCreateValue(context);
        lock (state.Gate)
        {
            if (context.Database.CurrentTransaction is null)
            {
                return false;
            }

            state.Disposables.Add(resource);
            return true;
        }
    }

    /// <summary>
    /// Registers <paramref name="action"/> to execute strictly after <paramref name="context"/>'s active
    /// transaction commits, or discards it cleanly if the transaction rolls back.
    /// Returns <see langword="false"/> when no transaction is active.
    /// </summary>
    public static bool TryRegisterPostCommitAction(
        DbContext? context,
        Func<CancellationToken, Task> action
    )
    {
        ArgumentNullException.ThrowIfNull(action);
        if (context?.Database.CurrentTransaction is null)
        {
            return false;
        }

        var state = PendingByContext.GetOrCreateValue(context);
        lock (state.Gate)
        {
            if (context.Database.CurrentTransaction is null)
            {
                return false;
            }

            state.PostCommitActions.Add(action);
            return true;
        }
    }

    /// <summary>
    /// Captures the current post-commit action count on <paramref name="context"/> as a savepoint
    /// boundary so rolled-back savepoints discard only actions registered inside that savepoint.
    /// </summary>
    public static int CapturePostCommitActionCheckpoint(DbContext? context)
    {
        if (context is null || !PendingByContext.TryGetValue(context, out var state))
        {
            return 0;
        }

        lock (state.Gate)
        {
            return state.PostCommitActions.Count;
        }
    }

    /// <summary>
    /// Discards post-commit actions registered after <paramref name="checkpoint"/> when an inner
    /// savepoint rolls back, while retaining earlier actions and all outer-transaction leases.
    /// </summary>
    public static void RollbackPostCommitActionsToCheckpoint(DbContext? context, int checkpoint)
    {
        if (
            checkpoint < 0
            || context is null
            || !PendingByContext.TryGetValue(context, out var state)
        )
        {
            return;
        }

        lock (state.Gate)
        {
            if (checkpoint < state.PostCommitActions.Count)
            {
                state.PostCommitActions.RemoveRange(
                    checkpoint,
                    state.PostCommitActions.Count - checkpoint
                );
            }
        }
    }

    /// <summary>
    /// Executes registered post-commit actions and then disposes all transaction-scoped resources
    /// registered for <paramref name="context"/>. Since database commit has already succeeded,
    /// individual post-commit action or lease-disposal failures are isolated and reported via
    /// diagnostics rather than escaping as commit failures; remaining actions and disposals still run.
    /// Safe and idempotent across repeated invocations.
    /// </summary>
    public static async Task CompleteCommittedAsync(
        DbContext? context,
        CancellationToken ct = default,
        ILogger? logger = null
    )
    {
        var (actions, disposables) = TakeAndClear(context);
        if (actions.Length == 0 && disposables.Length == 0)
        {
            return;
        }

        var diagnosticLogger = ResolveLogger(context, logger);
        try
        {
            foreach (var action in actions)
            {
                try
                {
                    await action(ct);
                }
                catch (Exception ex)
                {
                    ReportDiagnostic(
                        diagnosticLogger,
                        ex,
                        "Post-commit action failed after transaction commit succeeded."
                    );
                }
            }
        }
        finally
        {
            await DisposeAllSafelyAsync(disposables, diagnosticLogger);
        }
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteCommittedAsync"/> for synchronous transaction commit hooks.
    /// </summary>
    public static void CompleteCommitted(DbContext? context, ILogger? logger = null) =>
        CompleteCommittedAsync(context, CancellationToken.None, logger).GetAwaiter().GetResult();

    /// <summary>
    /// Discards post-commit actions (preserving rollback semantics) and best-effort disposes all
    /// transaction-scoped resources registered for <paramref name="context"/>, logging disposal
    /// failures without masking originating rollback exceptions. Safe and idempotent across repeated calls.
    /// </summary>
    public static async Task CompleteRolledBackAsync(DbContext? context, ILogger? logger = null)
    {
        var (_, disposables) = TakeAndClear(context);
        if (disposables.Length == 0)
        {
            return;
        }

        await DisposeAllSafelyAsync(disposables, ResolveLogger(context, logger));
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteRolledBackAsync"/> for synchronous rollback/dispose hooks.
    /// </summary>
    public static void CompleteRolledBack(DbContext? context, ILogger? logger = null) =>
        CompleteRolledBackAsync(context, logger).GetAwaiter().GetResult();

    private static (
        Func<CancellationToken, Task>[] Actions,
        IAsyncDisposable[] Disposables
    ) TakeAndClear(DbContext? context)
    {
        if (context is null || !PendingByContext.TryGetValue(context, out var state))
        {
            return ([], []);
        }

        lock (state.Gate)
        {
            if (state.PostCommitActions.Count == 0 && state.Disposables.Count == 0)
            {
                return ([], []);
            }

            var actions = state.PostCommitActions.ToArray();
            var disposables = state.Disposables.ToArray();
            state.PostCommitActions.Clear();
            state.Disposables.Clear();
            return (actions, disposables);
        }
    }

    private static ILogger? ResolveLogger(DbContext? context, ILogger? logger)
    {
        if (logger is not null)
        {
            return logger;
        }

        try
        {
            var factory =
                (context as IInfrastructure<IServiceProvider>)?.Instance?.GetService(
                    typeof(ILoggerFactory)
                ) as ILoggerFactory;
            return factory?.CreateLogger(
                "Core.Application.Abstractions.TransactionCompletionRegistry"
            );
        }
        catch
        {
            return null;
        }
    }

    private static async Task DisposeAllSafelyAsync(IAsyncDisposable[] disposables, ILogger? logger)
    {
        foreach (var resource in disposables)
        {
            try
            {
                await resource.DisposeAsync();
            }
            catch (Exception ex)
            {
                ReportDiagnostic(
                    logger,
                    ex,
                    "Failed to dispose transaction-scoped resource after transaction completion."
                );
            }
        }
    }

    private static void ReportDiagnostic(ILogger? logger, Exception ex, string message)
    {
        if (logger is not null)
        {
            logger.LogError(ex, message);
            return;
        }

        Trace.TraceError("{0}: {1}", message, ex);
    }
}
