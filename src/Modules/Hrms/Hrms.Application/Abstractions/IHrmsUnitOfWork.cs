using Core.Domain.Abstractions;

namespace Hrms.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Hrms module handlers strictly commit transactions to the HrmsDbContext.
      /// </summary>
public interface IHrmsUnitOfWork : IUnitOfWork
{
}