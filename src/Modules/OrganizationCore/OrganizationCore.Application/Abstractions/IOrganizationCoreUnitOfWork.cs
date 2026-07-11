using Core.Domain.Abstractions;

namespace OrganizationCore.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that OrganizationCore module handlers strictly commit transactions to the OrganizationCoreDbContext.
      /// </summary>
public interface IOrganizationCoreUnitOfWork : IUnitOfWork
{
}