using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for managing EditionCategory domain entities.
/// </summary>
public interface IEditionCategoryRepository : IRepository<EditionCategory, Guid>
{
    /// <summary>Get a paginated list of edition categories with optional search.</summary>
    Task<(IReadOnlyList<EditionCategory> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>Check if an edition category with the given name slug already exists.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Get an edition category by its unique name slug.</summary>
    Task<EditionCategory?> GetByNameAsync(string name, CancellationToken ct = default);
}
