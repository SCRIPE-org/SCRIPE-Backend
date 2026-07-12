using Core.Infrastructure.Persistence;
using Hrms.Application.Abstractions;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
      /// Hrms-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap HrmsDbContext.
      /// </summary>
public sealed class HrmsUnitOfWork : UnitOfWork, IHrmsUnitOfWork
{
public HrmsUnitOfWork(HrmsDbContext context) : base(context)
{
}
}