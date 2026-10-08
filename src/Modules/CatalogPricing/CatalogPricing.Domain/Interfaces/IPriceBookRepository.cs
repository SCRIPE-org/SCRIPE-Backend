using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceBook;

/// <summary>PriceBook repository interface.</summary>
/// <summary>
/// Represents the IPriceBookRepository type.
/// </summary>
public interface IPriceBookRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="code"/> is already used by a non-deleted price book for
    /// the tenant (ambient query filter scopes this).</summary>
    Task<bool> CodeExistsAsync(string code, CancellationToken ct = default);
}
