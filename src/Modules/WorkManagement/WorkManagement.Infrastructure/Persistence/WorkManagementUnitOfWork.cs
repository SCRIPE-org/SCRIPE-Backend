using Core.Infrastructure.Persistence;
using WorkManagement.Application.Abstractions;

namespace WorkManagement.Infrastructure.Persistence;

/// <summary>
      /// WorkManagement-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap WorkManagementDbContext.
      /// </summary>
public sealed class WorkManagementUnitOfWork : UnitOfWork, IWorkManagementUnitOfWork
{
public WorkManagementUnitOfWork(WorkManagementDbContext context) : base(context)
{
}
}