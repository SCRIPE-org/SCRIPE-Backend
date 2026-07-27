using Core.Infrastructure.Persistence;
using FacilityOperations.Application.Abstractions;

namespace FacilityOperations.Infrastructure.Persistence;

/// <summary>
      /// FacilityOperations-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap FacilityOperationsDbContext.
      /// </summary>
public sealed class FacilityOperationsUnitOfWork : UnitOfWork, IFacilityOperationsUnitOfWork
{
public FacilityOperationsUnitOfWork(FacilityOperationsDbContext context) : base(context)
{
}
}