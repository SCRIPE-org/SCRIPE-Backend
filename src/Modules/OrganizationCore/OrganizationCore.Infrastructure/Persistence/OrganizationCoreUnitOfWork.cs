using Core.Infrastructure.Persistence;
using OrganizationCore.Application.Abstractions;

namespace OrganizationCore.Infrastructure.Persistence;

/// <summary>
      /// OrganizationCore-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap OrganizationCoreDbContext.
      /// </summary>
public sealed class OrganizationCoreUnitOfWork : UnitOfWork, IOrganizationCoreUnitOfWork
{
public OrganizationCoreUnitOfWork(OrganizationCoreDbContext context) : base(context)
{
}
}