using Core.Infrastructure.Persistence;
using CRM.Application.Abstractions;

namespace CRM.Infrastructure.Persistence;

/// <summary>
      /// CRM-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap CRMDbContext.
      /// </summary>
public sealed class CRMUnitOfWork : UnitOfWork, ICRMUnitOfWork
{
public CRMUnitOfWork(CRMDbContext context) : base(context)
{
}
}