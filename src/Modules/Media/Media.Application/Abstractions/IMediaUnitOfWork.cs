using Core.Domain.Abstractions;

namespace Media.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Media module handlers strictly commit transactions to the MediaDbContext.
      /// </summary>
public interface IMediaUnitOfWork : IUnitOfWork
{
}