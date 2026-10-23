namespace Core.Domain.Abstractions;

/// <summary>
/// Contract for entities participating in optimistic concurrency control via a portable RowVersion token.
/// </summary>
public interface IConcurrencyAwareEntity
{
    /// <summary>
    /// Concurrency token (16-byte GUID array, portable across PostgreSQL, SQL Server, and Oracle).
    /// </summary>
    byte[]? RowVersion { get; }

    /// <summary>
    /// Advances the concurrency token prior to persistence.
    /// </summary>
    void AdvanceRowVersion();
}
