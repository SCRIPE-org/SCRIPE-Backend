using Core.Domain.Abstractions;

namespace Integrations.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Integrations module handlers strictly commit transactions to the IntegrationsDbContext.
      /// </summary>
public interface IIntegrationsUnitOfWork : IUnitOfWork
{
}