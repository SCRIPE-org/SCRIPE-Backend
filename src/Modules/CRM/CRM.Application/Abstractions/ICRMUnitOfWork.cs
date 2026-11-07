using Core.Domain.Abstractions;

namespace CRM.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that CRM module handlers strictly commit transactions to the CRMDbContext.
      /// </summary>
public interface ICRMUnitOfWork : IUnitOfWork
{
}