using Core.Domain.Abstractions;

namespace Plugins.Application.Abstractions;

/// <summary>
/// Unit of work contract scoped to the Plugins module DbContext.
/// Ensures atomic persistence for all plugin-related repository operations.
/// </summary>
public interface IPluginsUnitOfWork : IUnitOfWork { }
