using Core.Infrastructure.Persistence;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap IdentityDbContext.
/// </summary>
public sealed class IdentityUnitOfWork : UnitOfWork, IIdentityUnitOfWork
{
    /// <summary>
    /// Initializes a new instance of <see cref="IdentityUnitOfWork"/>.
    /// </summary>
    public IdentityUnitOfWork(IdentityDbContext context)
        : base(context) { }
}
