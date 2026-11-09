using Communication.Application.Abstractions;
using Core.Infrastructure.Persistence;

namespace Communication.Infrastructure.Persistence;

/// <summary>
/// Communication-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap CommunicationDbContext.
/// </summary>
public sealed class CommunicationUnitOfWork : UnitOfWork, ICommunicationUnitOfWork
{
    public CommunicationUnitOfWork(CommunicationDbContext context)
        : base(context) { }
}
