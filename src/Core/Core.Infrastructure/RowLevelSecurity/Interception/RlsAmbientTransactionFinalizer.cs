using System.Data;
using System.Data.Common;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity.Interception;

/// <summary>
/// Safely commits, rolls back, and disposes interceptor-managed PostgreSQL ambient transactions
/// while clearing transaction fingerprint tracking in <see cref="RlsSessionStateTracker"/>.
/// </summary>
internal static class RlsAmbientTransactionFinalizer
{
    public static void CommitAndDispose(
        DbCommand command,
        RlsAmbientTransactionLease lease,
        RlsSessionStateTracker tracker,
        ILogger logger
    )
    {
        var tx = lease.Transaction;
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
                tx.Commit();
        }
        catch
        {
            lease.MarkFaulted();
            try
            {
                if (tx.Connection is { State: ConnectionState.Open })
                    tx.Rollback();
            }
            catch (Exception rollbackEx)
            {
                logger.LogDebug(
                    rollbackEx,
                    "Best-effort rollback after failed commit of interceptor-managed PostgreSQL RLS transaction encountered an error."
                );
            }

            throw;
        }
        finally
        {
            tracker.ClearTransaction(tx);
            tx.Dispose();
        }
    }

    public static async Task CommitAndDisposeAsync(
        DbCommand command,
        RlsAmbientTransactionLease lease,
        RlsSessionStateTracker tracker,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        var tx = lease.Transaction;
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
                await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            lease.MarkFaulted();
            try
            {
                if (tx.Connection is { State: ConnectionState.Open })
                    await tx.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackEx)
            {
                logger.LogDebug(
                    rollbackEx,
                    "Best-effort async rollback after failed commit of interceptor-managed PostgreSQL RLS transaction encountered an error."
                );
            }

            throw;
        }
        finally
        {
            tracker.ClearTransaction(tx);
            await tx.DisposeAsync();
        }
    }

    public static void RollbackAndDispose(
        DbCommand command,
        DbTransaction tx,
        RlsSessionStateTracker tracker,
        ILogger logger
    )
    {
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
                tx.Rollback();
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Best-effort rollback of interceptor-managed PostgreSQL RLS transaction encountered an error."
            );
        }
        finally
        {
            tracker.ClearTransaction(tx);
            try
            {
                tx.Dispose();
            }
            catch
            {
                // Ignore disposal errors when connection was already aborted.
            }
        }
    }

    public static async Task RollbackAndDisposeAsync(
        DbCommand command,
        DbTransaction tx,
        RlsSessionStateTracker tracker,
        ILogger logger
    )
    {
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
                await tx.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Best-effort async rollback of interceptor-managed PostgreSQL RLS transaction encountered an error."
            );
        }
        finally
        {
            tracker.ClearTransaction(tx);
            try
            {
                await tx.DisposeAsync();
            }
            catch
            {
                // Ignore disposal errors when connection was already aborted.
            }
        }
    }
}
