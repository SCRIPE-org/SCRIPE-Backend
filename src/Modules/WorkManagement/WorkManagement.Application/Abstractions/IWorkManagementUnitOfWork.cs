using Core.Domain.Abstractions;

namespace WorkManagement.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that WorkManagement module handlers strictly commit transactions to the WorkManagementDbContext.
      /// </summary>
public interface IWorkManagementUnitOfWork : IUnitOfWork
{
}