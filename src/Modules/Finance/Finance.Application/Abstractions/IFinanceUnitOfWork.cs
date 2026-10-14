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
}
