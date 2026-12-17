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

    /// <summary>Roll back the current transaction; cleanup completes even if the request was cancelled.</summary>
    /// <param name="ct">The request token is ignored for rollback cleanup.</param>
    Task RollbackTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Execute an operation inside a database transaction, compatible with retrying execution strategies.
    /// A failed or cancelled operation is rolled back without honoring request cancellation during cleanup.
    /// When EnableRetryOnFailure is configured, direct BeginTransaction calls are not supported;
    /// this method wraps the entire operation as a retriable unit using the execution strategy.
    /// </summary>
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default
    );

    /// <summary>
    /// Execute an operation inside a database transaction that returns a result,
    /// compatible with retrying execution strategies. A failed or cancelled operation is rolled back
    /// without honoring request cancellation during cleanup.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default
    );

    /// <summary>
    /// Execute an operation inside a database transaction with a specific <see cref="IsolationLevel"/>,
    /// compatible with retrying execution strategies (<c>EnableRetryOnFailure</c>).
    /// </summary>
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    ) => ExecuteInTransactionAsync(operation, ct);

    /// <summary>
    /// Execute an operation inside a database transaction with a specific <see cref="IsolationLevel"/>
    /// that returns a result, compatible with retrying execution strategies (<c>EnableRetryOnFailure</c>).
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    ) => ExecuteInTransactionAsync(operation, ct);

    /// <summary>
    /// Indicates whether the backing context currently participates in an open database transaction.
    /// </summary>
    bool HasActiveTransaction => false;

    /// <summary>
    /// Enlists <paramref name="resource"/> to be disposed strictly after the currently active
    /// transaction commits or rolls back. Returns <see langword="false"/> when no active transaction
    /// tracks deferred disposal.
    /// </summary>
    bool TryDeferDisposalUntilTransactionEnd(IAsyncDisposable resource) => false;

    /// <summary>
    /// Registers an asynchronous callback to execute only after the currently active transaction
    /// commits (discarded cleanly if rolled back). Returns <see langword="false"/> when no active
    /// transaction tracks post-commit callbacks.
    /// </summary>
    bool TryRegisterPostCommitAction(Func<CancellationToken, Task> action) => false;
}
