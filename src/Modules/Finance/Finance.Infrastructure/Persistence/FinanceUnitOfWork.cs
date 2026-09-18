using Core.Infrastructure.Persistence;
using Finance.Application.Abstractions;

namespace Finance.Infrastructure.Persistence;

/// <summary>
      /// Finance-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap FinanceDbContext.
      /// </summary>
public sealed class FinanceUnitOfWork : UnitOfWork, IFinanceUnitOfWork
{
public FinanceUnitOfWork(FinanceDbContext context) : base(context)
{
}
}