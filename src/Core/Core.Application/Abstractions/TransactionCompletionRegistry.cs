using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Core.Application.Abstractions;

/// <summary>
/// Tracks transaction-scoped async disposables (e.g. distributed quota leases) and post-commit
/// callbacks bound to both the owning <see cref="DbContext"/> and exact EF transaction identity so
/// outer transactions hold locks across commit, post-commit delivery executes strictly after DB
/// commit, and abandoned/disposed prior transactions can never leak callbacks into a later commit.
/// </summary>
public static partial class TransactionCompletionRegistry
{
    private sealed class OutcomeState
    {
        public object Gate { get; } = new();
        public Guid? ActiveTransactionId { get; set; }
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

        IAsyncDisposable[] staleDisposables = [];
        var state = PendingByContext.GetOrCreateValue(context);
        lock (state.Gate)
        {
            var currentTx = context.Database.CurrentTransaction;
            if (currentTx is null)
            {
                return false;
            }

            staleDisposables = ResetIfTransactionChangedLocked(state, currentTx.TransactionId);
            state.Disposables.Add(resource);
        }

        if (staleDisposables.Length > 0)
        {
            DisposeAllSafelySync(staleDisposables, ResolveLogger(context, null));
        }

        return true;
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

        IAsyncDisposable[] staleDisposables = [];
        var state = PendingByContext.GetOrCreateValue(context);
        lock (state.Gate)
        {
            var currentTx = context.Database.CurrentTransaction;
            if (currentTx is null)
            {
                return false;
            }

            staleDisposables = ResetIfTransactionChangedLocked(state, currentTx.TransactionId);
            state.PostCommitActions.Add(action);
        }

        if (staleDisposables.Length > 0)
        {
            DisposeAllSafelySync(staleDisposables, ResolveLogger(context, null));
        }

        return true;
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

        var currentTxId = context.Database.CurrentTransaction?.TransactionId;
        lock (state.Gate)
        {
            if (currentTxId.HasValue && state.ActiveTransactionId != currentTxId.Value)
            {
                return 0;
            }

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

        var currentTxId = context.Database.CurrentTransaction?.TransactionId;
        lock (state.Gate)
        {
            if (currentTxId.HasValue && state.ActiveTransactionId != currentTxId.Value)
            {
                return;
            }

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
    /// Discards and disposes any orphaned registrations left behind by an earlier abandoned or
    /// directly disposed transaction before a new <paramref name="activeTransactionId"/> proceeds.
    /// </summary>
    public static async Task DiscardStaleTransactionsAsync(
        DbContext? context,
        Guid activeTransactionId,
        ILogger? logger = null
    )
    {
        if (context is null || !PendingByContext.TryGetValue(context, out var state))
        {
            return;
        }

        IAsyncDisposable[] staleDisposables = [];
        lock (state.Gate)
        {
            if (
                state.ActiveTransactionId.HasValue
                && state.ActiveTransactionId.Value != activeTransactionId
            )
            {
                staleDisposables = DrainAllLocked(state);
                state.ActiveTransactionId = activeTransactionId;
            }
        }

        if (staleDisposables.Length > 0)
        {
            await DisposeAllSafelyAsync(staleDisposables, ResolveLogger(context, logger));
        }
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="DiscardStaleTransactionsAsync"/>.
    /// </summary>
    public static void DiscardStaleTransactions(
        DbContext? context,
        Guid activeTransactionId,
        ILogger? logger = null
    ) =>
        DiscardStaleTransactionsAsync(context, activeTransactionId, logger)
            .GetAwaiter()
            .GetResult();

    /// <summary>
    /// Executes registered post-commit actions belonging to <paramref name="transactionId"/> (or any
    /// active registration when omitted) and then disposes all transaction-scoped resources.
    /// Guaranteed non-throwing after database commit so post-commit or logging errors never mask
    /// committed writes or trigger rollback handling.
    /// </summary>
    public static async Task CompleteCommittedAsync(
        DbContext? context,
        CancellationToken ct = default,
        ILogger? logger = null,
        Guid? transactionId = null
    )
    {
        var (actions, disposables, staleDisposables) = TakeForCommit(context, transactionId);
        if (actions.Length == 0 && disposables.Length == 0 && staleDisposables.Length == 0)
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
            if (staleDisposables.Length > 0)
            {
                await DisposeAllSafelyAsync(staleDisposables, diagnosticLogger);
            }

            await DisposeAllSafelyAsync(disposables, diagnosticLogger);
        }
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteCommittedAsync"/> for synchronous transaction commit hooks.
    /// </summary>
    public static void CompleteCommitted(
        DbContext? context,
        ILogger? logger = null,
        Guid? transactionId = null
    ) =>
        CompleteCommittedAsync(context, CancellationToken.None, logger, transactionId)
            .GetAwaiter()
            .GetResult();

    /// <summary>
    /// Discards post-commit actions (preserving rollback semantics) and best-effort disposes all
    /// transaction-scoped resources registered for <paramref name="context"/>, logging disposal
    /// failures without masking originating rollback exceptions. Safe and idempotent across repeated calls.
    /// </summary>
    public static async Task CompleteRolledBackAsync(
        DbContext? context,
        ILogger? logger = null,
        Guid? transactionId = null
    )
    {
        var disposables = TakeForRollback(context, transactionId);
        if (disposables.Length == 0)
        {
            return;
        }

        await DisposeAllSafelyAsync(disposables, ResolveLogger(context, logger));
    }

    /// <summary>
    /// Synchronous wrapper around <see cref="CompleteRolledBackAsync"/> for synchronous rollback/dispose hooks.
    /// </summary>
    public static void CompleteRolledBack(
        DbContext? context,
        ILogger? logger = null,
        Guid? transactionId = null
    ) => CompleteRolledBackAsync(context, logger, transactionId).GetAwaiter().GetResult();
}
