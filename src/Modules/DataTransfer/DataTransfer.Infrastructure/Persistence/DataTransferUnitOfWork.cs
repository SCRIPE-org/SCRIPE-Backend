using Core.Infrastructure.Persistence;
using DataTransfer.Application.Abstractions;

namespace DataTransfer.Infrastructure.Persistence;

/// <summary>
      /// DataTransfer-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap DataTransferDbContext.
      /// </summary>
public sealed class DataTransferUnitOfWork : UnitOfWork, IDataTransferUnitOfWork
{
public DataTransferUnitOfWork(DataTransferDbContext context) : base(context)
{
}
}