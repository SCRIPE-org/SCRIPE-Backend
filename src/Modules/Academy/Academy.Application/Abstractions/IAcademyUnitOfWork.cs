using Core.Domain.Abstractions;

namespace Academy.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Academy module handlers strictly commit transactions to the AcademyDbContext.
      /// </summary>
public interface IAcademyUnitOfWork : IUnitOfWork
{
}