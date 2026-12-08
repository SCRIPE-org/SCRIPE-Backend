using System.Data.Common;

namespace Core.Infrastructure.RowLevelSecurity.Interception;

/// <summary>
/// Reference-counted lease tracking an interceptor-managed ambient PostgreSQL transaction shared
/// across split-query commands executing concurrently on the same connection.
/// </summary>
internal sealed class RlsAmbientTransactionLease
{
    private int _faulted;
    private int _terminated;

    public required DbConnection Connection { get; init; }
    public required DbTransaction Transaction { get; init; }
    public int RefCount;

    public bool IsFaulted => Volatile.Read(ref _faulted) != 0;

    public void MarkFaulted() => Interlocked.Exchange(ref _faulted, 1);

    public bool TryMarkTerminated() => Interlocked.CompareExchange(ref _terminated, 1, 0) == 0;
}
