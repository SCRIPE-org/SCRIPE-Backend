using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.TaxCategory;

/// <summary>TaxCategory repository interface.</summary>
/// <summary>
/// Represents the ITaxCategoryRepository type.
/// </summary>
public interface ITaxCategoryRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="code"/> is already used by a non-deleted tax category for
    /// the tenant (ambient query filter scopes this).</summary>
    Task<bool> CodeExistsAsync(string code, CancellationToken ct = default);
}
