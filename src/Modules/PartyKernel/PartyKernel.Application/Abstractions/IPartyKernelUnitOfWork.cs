using Core.Domain.Abstractions;

namespace PartyKernel.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that PartyKernel module handlers strictly commit transactions to the PartyKernelDbContext.
      /// </summary>
public interface IPartyKernelUnitOfWork : IUnitOfWork
{
}