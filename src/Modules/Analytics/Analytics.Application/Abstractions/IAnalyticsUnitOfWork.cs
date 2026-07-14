using Core.Domain.Abstractions;

namespace Analytics.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Analytics module handlers strictly commit transactions to the AnalyticsDbContext.
      /// </summary>
public interface IAnalyticsUnitOfWork : IUnitOfWork
{
}