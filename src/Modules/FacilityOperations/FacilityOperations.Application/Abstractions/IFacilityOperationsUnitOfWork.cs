using Core.Domain.Abstractions;

namespace FacilityOperations.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that FacilityOperations module handlers strictly commit transactions to the FacilityOperationsDbContext.
      /// </summary>
public interface IFacilityOperationsUnitOfWork : IUnitOfWork
{
}