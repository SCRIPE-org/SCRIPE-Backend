using Analytics.Application.Abstractions;
using Core.Infrastructure.Persistence;

namespace Analytics.Infrastructure.Persistence;

/// <summary>
/// Analytics-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap AnalyticsDbContext.
/// </summary>
public sealed class AnalyticsUnitOfWork : UnitOfWork, IAnalyticsUnitOfWork
{
    public AnalyticsUnitOfWork(AnalyticsDbContext context)
        : base(context) { }
}
