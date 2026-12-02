using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.CatalogItem;

/// <summary>CatalogItem repository interface.</summary>
/// <summary>
/// Represents the ICatalogItemRepository type.
/// </summary>
public interface ICatalogItemRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="code"/> is already used by a non-deleted catalog item for
    /// the tenant (ambient query filter scopes this).</summary>
    Task<bool> CodeExistsAsync(string code, CancellationToken ct = default);
}
