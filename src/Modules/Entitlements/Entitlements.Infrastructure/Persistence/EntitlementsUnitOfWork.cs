
using Core.Infrastructure.Persistence;
using Entitlements.Application.Abstractions;

namespace Entitlements.Infrastructure.Persistence;

/// <summary>
/// Entitlements-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap EntitlementsDbContext.
/// </summary>
public sealed class EntitlementsUnitOfWork : UnitOfWork, IEntitlementsUnitOfWork
{
    public EntitlementsUnitOfWork(EntitlementsDbContext context)
        : base(context) { }
}
