using Core.Infrastructure.Persistence;
using Analytics.Application.Abstractions;

namespace Analytics.Infrastructure.Persistence;

/// <summary>
      /// Analytics-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap AnalyticsDbContext.
      /// </summary>
public sealed class AnalyticsUnitOfWork : UnitOfWork, IAnalyticsUnitOfWork
{
public AnalyticsUnitOfWork(AnalyticsDbContext context) : base(context)
{
}
}