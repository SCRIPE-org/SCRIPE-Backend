using Core.Infrastructure.Persistence;
using Plugins.Application.Abstractions;

namespace Plugins.Infrastructure.Persistence;

public sealed class PluginsUnitOfWork : UnitOfWork, IPluginsUnitOfWork
{
    public PluginsUnitOfWork(PluginsDbContext context) : base(context)
    {
    }
}
