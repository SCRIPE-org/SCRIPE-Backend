using Core.Domain.Abstractions;

namespace Compliance.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Compliance module handlers strictly commit transactions to the ComplianceDbContext.
      /// </summary>
public interface IComplianceUnitOfWork : IUnitOfWork
{
}