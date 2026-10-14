using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Finance.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that Finance module handlers strictly commit transactions to the FinanceDbContext.
/// </summary>
public interface IFinanceUnitOfWork : IUnitOfWork
{
    /// <summary>Returns true only for a provider-confirmed unique-key violation.</summary>
    bool IsUniqueConstraintViolation(DbUpdateException exception);

    /// <summary>
    /// Detaches pending entities after a failed save so a replay result cannot leave stale
    /// financial mutations available to a later save in the same scoped context.
    /// </summary>
    void DiscardTrackedChangesAfterFailedSave();
}
