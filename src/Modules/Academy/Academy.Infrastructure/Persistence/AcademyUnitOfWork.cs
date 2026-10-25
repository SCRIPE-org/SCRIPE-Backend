using Core.Infrastructure.Persistence;
using Academy.Application.Abstractions;

namespace Academy.Infrastructure.Persistence;

/// <summary>
      /// Academy-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap AcademyDbContext.
      /// </summary>
public sealed class AcademyUnitOfWork : UnitOfWork, IAcademyUnitOfWork
{
public AcademyUnitOfWork(AcademyDbContext context) : base(context)
{
}
}