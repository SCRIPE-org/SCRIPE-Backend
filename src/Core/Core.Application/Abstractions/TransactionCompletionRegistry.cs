using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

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
    /// Executes registered post-commit actions and then disposes all transaction-scoped resources
    /// registered for <paramref name="context"/>. Safe and idempotent across repeated invocations.
    /// </summary>
    public static async Task CompleteCommittedAsync(
        DbContext? context,
        CancellationToken ct = default
    )
    {
        var (actions, disposables) = TakeAndClear(context);
        if (actions.Length == 0 && disposables.Length == 0)
        {
            return;
        }

        try
        {
            foreach (var action in actions)
            {
                await action(ct);
            }
        }
        finally
        {
            await DisposeAllSafelyAsync(disposables);
        }
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteCommittedAsync"/> for synchronous transaction commit hooks.
    /// </summary>
    public static void CompleteCommitted(DbContext? context) =>
        CompleteCommittedAsync(context, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>
    /// Discards post-commit actions (preserving rollback semantics) and disposes all transaction-scoped
    /// resources registered for <paramref name="context"/>. Safe and idempotent across repeated invocations.
    /// </summary>
    public static async Task CompleteRolledBackAsync(DbContext? context)
    {
        var (_, disposables) = TakeAndClear(context);
        if (disposables.Length == 0)
        {
            return;
        }

        await DisposeAllSafelyAsync(disposables);
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteRolledBackAsync"/> for synchronous rollback/dispose hooks.
    /// </summary>
    public static void CompleteRolledBack(DbContext? context) =>
        CompleteRolledBackAsync(context).GetAwaiter().GetResult();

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

    private static async Task DisposeAllSafelyAsync(IAsyncDisposable[] disposables)
    {
        List<Exception>? exceptions = null;
        foreach (var resource in disposables)
        {
            try
            {
                await resource.DisposeAsync();
            }
            catch (Exception ex)
            {
                exceptions ??= [];
                exceptions.Add(ex);
            }
        }

        if (exceptions is { Count: > 0 })
        {
            throw new AggregateException(
                "One or more transaction-scoped resources failed to dispose.",
                exceptions
            );
        }
    }
}
