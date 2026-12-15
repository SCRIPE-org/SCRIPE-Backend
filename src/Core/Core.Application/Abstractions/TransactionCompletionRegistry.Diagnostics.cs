using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Core.Application.Abstractions;

public static partial class TransactionCompletionRegistry
{
    private static IAsyncDisposable[] ResetIfTransactionChangedLocked(
        OutcomeState state,
        Guid currentTxId
    )
    {
        if (state.ActiveTransactionId.HasValue && state.ActiveTransactionId.Value != currentTxId)
        {
            var stale = DrainAllLocked(state);
            state.ActiveTransactionId = currentTxId;
            return stale;
        }

        state.ActiveTransactionId = currentTxId;
        return [];
    }

    private static IAsyncDisposable[] DrainAllLocked(OutcomeState state)
    {
        var disposables = state.Disposables.ToArray();
        state.PostCommitActions.Clear();
        state.Disposables.Clear();
        state.ActiveTransactionId = null;
        return disposables;
    }

    private static (
        Func<CancellationToken, Task>[] Actions,
        IAsyncDisposable[] Disposables,
        IAsyncDisposable[] StaleDisposables
    ) TakeForCommit(DbContext? context, Guid? expectedTransactionId)
    {
        if (context is null || !PendingByContext.TryGetValue(context, out var state))
        {
            return ([], [], []);
        }

        lock (state.Gate)
        {
            if (state.PostCommitActions.Count == 0 && state.Disposables.Count == 0)
            {
                state.ActiveTransactionId = null;
                return ([], [], []);
            }

            if (
                expectedTransactionId.HasValue
                && state.ActiveTransactionId.HasValue
                && state.ActiveTransactionId.Value != expectedTransactionId.Value
            )
            {
                var stale = DrainAllLocked(state);
                return ([], [], stale);
            }

            var actions = state.PostCommitActions.ToArray();
            var disposables = state.Disposables.ToArray();
            state.PostCommitActions.Clear();
            state.Disposables.Clear();
            state.ActiveTransactionId = null;
            return (actions, disposables, []);
        }
    }

    private static IAsyncDisposable[] TakeForRollback(
        DbContext? context,
        Guid? expectedTransactionId
    )
    {
        if (context is null || !PendingByContext.TryGetValue(context, out var state))
        {
            return [];
        }

        lock (state.Gate)
        {
            if (state.PostCommitActions.Count == 0 && state.Disposables.Count == 0)
            {
                state.ActiveTransactionId = null;
                return [];
            }

            if (
                expectedTransactionId.HasValue
                && state.ActiveTransactionId.HasValue
                && state.ActiveTransactionId.Value != expectedTransactionId.Value
            )
            {
                // Orphaned earlier registrations belong to an abandoned transaction; still discard/dispose them cleanly.
                return DrainAllLocked(state);
            }

            return DrainAllLocked(state);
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

    private static void DisposeAllSafelySync(IAsyncDisposable[] disposables, ILogger? logger)
    {
        foreach (var resource in disposables)
        {
            try
            {
                resource.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                ReportDiagnostic(
                    logger,
                    ex,
                    "Failed to dispose orphaned transaction-scoped resource before new transaction."
                );
            }
        }
    }

    private static void ReportDiagnostic(ILogger? logger, Exception ex, string message)
    {
        if (logger is not null)
        {
            try
            {
                logger.LogError(ex, message);
                return;
            }
            catch
            {
                // Never allow a failing diagnostic logger to mask transaction outcomes or halt cleanup.
            }
        }

        try
        {
            Trace.TraceError("{0}: {1}", message, ex);
        }
        catch
        {
            // Ignore trace listener failures during best-effort diagnostics.
        }
    }
}
