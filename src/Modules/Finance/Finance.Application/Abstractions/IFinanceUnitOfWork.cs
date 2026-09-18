using Core.Domain.Abstractions;

namespace Finance.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Finance module handlers strictly commit transactions to the FinanceDbContext.
      /// </summary>
public interface IFinanceUnitOfWork : IUnitOfWork
{
}