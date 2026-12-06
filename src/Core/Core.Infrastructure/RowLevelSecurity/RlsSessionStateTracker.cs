using System.Data.Common;
using System.Runtime.CompilerServices;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped tracker recording the last applied RLS context fingerprint per active
/// <see cref="DbTransaction"/> and <see cref="DbConnection"/> using weak references
/// so repeated commands within the same transaction or connection pay zero extra round-trips.
/// </summary>
public sealed class RlsSessionStateTracker
{
    private readonly ConditionalWeakTable<DbTransaction, StampedState> _transactionFingerprints =
        new();
    private readonly ConditionalWeakTable<DbConnection, StampedState> _connectionFingerprints =
        new();

    /// <summary>
    /// Checks whether <paramref name="transaction"/> already has <paramref name="fingerprint"/> applied.
    /// </summary>
    public bool IsTransactionStamped(DbTransaction transaction, string fingerprint) =>
        _transactionFingerprints.TryGetValue(transaction, out var state)
        && string.Equals(state.Fingerprint, fingerprint, StringComparison.Ordinal);

    /// <summary>
    /// Records <paramref name="fingerprint"/> as the active RLS context on <paramref name="transaction"/>.
    /// </summary>
    public void MarkTransactionStamped(DbTransaction transaction, string fingerprint)
    {
        var state = _transactionFingerprints.GetOrCreateValue(transaction);
        state.Fingerprint = fingerprint;
    }

    /// <summary>
    /// Clears any tracked fingerprint for <paramref name="transaction"/>.
    /// </summary>
    public void ClearTransaction(DbTransaction transaction) =>
        _transactionFingerprints.Remove(transaction);

    /// <summary>
    /// Checks whether <paramref name="connection"/> already has <paramref name="fingerprint"/> applied.
    /// </summary>
    public bool IsConnectionStamped(DbConnection connection, string fingerprint) =>
        _connectionFingerprints.TryGetValue(connection, out var state)
        && string.Equals(state.Fingerprint, fingerprint, StringComparison.Ordinal);

    /// <summary>
    /// Records <paramref name="fingerprint"/> as the active RLS context on <paramref name="connection"/>.
    /// </summary>
    public void MarkConnectionStamped(DbConnection connection, string fingerprint)
    {
        var state = _connectionFingerprints.GetOrCreateValue(connection);
        state.Fingerprint = fingerprint;
    }

    /// <summary>
    /// Clears any tracked fingerprint for <paramref name="connection"/>.
    /// </summary>
    public void ClearConnection(DbConnection connection) =>
        _connectionFingerprints.Remove(connection);

    private sealed class StampedState
    {
        public string Fingerprint { get; set; } = string.Empty;
    }
}
