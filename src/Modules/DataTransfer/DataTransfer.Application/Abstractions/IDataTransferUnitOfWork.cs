using Core.Domain.Abstractions;

namespace DataTransfer.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that DataTransfer module handlers strictly commit transactions to the DataTransferDbContext.
      /// </summary>
public interface IDataTransferUnitOfWork : IUnitOfWork
{
}