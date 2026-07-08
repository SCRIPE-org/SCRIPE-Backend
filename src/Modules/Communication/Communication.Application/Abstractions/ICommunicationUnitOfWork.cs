using Core.Domain.Abstractions;

namespace Communication.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Communication module handlers strictly commit transactions to the CommunicationDbContext.
      /// </summary>
public interface ICommunicationUnitOfWork : IUnitOfWork
{
}