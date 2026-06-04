using System.Data;

namespace Core.Domain.Abstractions;

/// <summary>
/// Unit of Work pattern for managing transactions across repositories.
/// </summary>
public interface IUnitOfWork : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// Save all pending changes to the database
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Begin a new transaction
    /// </summary>
    Task BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Begin a new transaction with a specific isolation level.
    /// IMPORTANT: Avoid IsolationLevel.Serializable for write-heavy transactions (Oracle ORA-08177).
    /// </summary>
    Task BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken ct = default);

    /// <summary>
    /// Commit the current transaction
    /// </summary>
    Task CommitTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Rollback the current transaction
    /// </summary>
    Task RollbackTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Execute an operation inside a database transaction, compatible with retrying execution strategies.
    /// When EnableRetryOnFailure is configured, direct BeginTransaction calls are not supported;
    /// this method wraps the entire operation as a retriable unit using the execution strategy.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default);

    /// <summary>
    /// Execute an operation inside a database transaction that returns a result,
    /// compatible with retrying execution strategies.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default);
}
