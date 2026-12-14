using Core.Domain.Abstractions;

namespace CustomFields.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that CustomFields module handlers strictly commit transactions to the CustomFieldsDbContext.
/// </summary>
public interface ICustomFieldsUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Returns true when <paramref name="exception"/> represents a unique-constraint conflict
    /// raised while persisting CustomFields changes.
    /// </summary>
    bool IsUniqueConstraintViolation(Exception exception);

    /// <summary>
    /// Returns true when <paramref name="exception"/> represents an optimistic-concurrency conflict
    /// raised while persisting CustomFields changes.
    /// </summary>
    bool IsConcurrencyConflict(Exception exception);

    /// <summary>
    /// Clears EF tracked entities before replaying a retried execution-strategy transaction so a
    /// rolled-back <c>SaveChangesAsync</c> cannot leave an empty change tracker on retry.
    /// </summary>
    void ResetTracker() { }
}
