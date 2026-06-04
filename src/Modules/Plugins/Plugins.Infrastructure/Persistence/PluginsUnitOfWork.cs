using Core.Infrastructure.Persistence;
using Plugins.Application.Abstractions;

namespace Plugins.Infrastructure.Persistence;

/// <summary>
/// Concrete unit of work scoped to the Plugins DbContext.
/// Delegates SaveChangesAsync to the underlying EF Core context.
/// </summary>
public sealed class PluginsUnitOfWork : UnitOfWork, IPluginsUnitOfWork
{
    public PluginsUnitOfWork(PluginsDbContext context) : base(context)
    {
    }
}
