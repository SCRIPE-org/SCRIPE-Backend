using Core.Infrastructure.Persistence;
using PartyKernel.Application.Abstractions;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
      /// PartyKernel-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap PartyKernelDbContext.
      /// </summary>
public sealed class PartyKernelUnitOfWork : UnitOfWork, IPartyKernelUnitOfWork
{
public PartyKernelUnitOfWork(PartyKernelDbContext context) : base(context)
{
}
}