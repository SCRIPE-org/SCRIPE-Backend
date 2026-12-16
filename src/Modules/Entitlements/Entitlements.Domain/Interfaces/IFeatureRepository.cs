using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

using Entity = Entities.Feature;

/// <summary>
/// Feature repository interface
/// </summary>
public interface IFeatureRepository : IRepository<Entity, Guid>
{
    /// <summary>Get paginated list of features with optional search.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get paginated projected list of features with optional search.</summary>
    Task<(IReadOnlyList<TResult> Items, int TotalCount)> GetProjectedPagedAsync<TResult>(
        int page,
        int pageSize,
        string? search,
        Expression<Func<Entity, TResult>> selector,
        CancellationToken ct = default
    );

    /// <summary>Check if a feature with the given name already exists.</summary>
    Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get a feature by its unique name (e.g. "Identity.MaxAdminsPerTenant").</summary>
    Task<Entity?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Get all features for a given module (e.g. "Identity").</summary>
    Task<IReadOnlyList<Entity>> GetByModuleAsync(
        string module,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get ALL active (non-deleted) features. Used for edition auto-initialization.</summary>
    Task<IReadOnlyList<Entity>> GetAllActiveAsync(CancellationToken cancellationToken = default);
}
