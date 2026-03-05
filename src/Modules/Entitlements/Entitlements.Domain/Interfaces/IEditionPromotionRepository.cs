namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for edition promotions.
/// </summary>
public interface IEditionPromotionRepository
{
    /// <summary>Get all promotions for an edition.</summary>
    Task<List<Entities.EditionPromotion>> GetByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    );

    /// <summary>Get a specific promotion by ID.</summary>
    Task<Entities.EditionPromotion?> GetByIdAsync(Guid promotionId, CancellationToken ct = default);

    /// <summary>Find a promotion by promo code (case-insensitive).</summary>
    Task<Entities.EditionPromotion?> GetByPromoCodeAsync(
        Guid editionId,
        string promoCode,
        CancellationToken ct = default
    );

    /// <summary>Add a new promotion.</summary>
    Task AddAsync(Entities.EditionPromotion promotion, CancellationToken ct = default);

    /// <summary>Delete a promotion (soft delete via IsDeleted).</summary>
    Task DeleteAsync(Guid promotionId, CancellationToken ct = default);

    /// <summary>Find a promotion by promo code including soft-deleted records (for constraint conflict resolution).</summary>
    Task<Entities.EditionPromotion?> GetByPromoCodeIncludingDeletedAsync(
        Guid editionId,
        string promoCode,
        CancellationToken ct = default
    );

    /// <summary>Physically remove a promotion record (hard delete — used to clear soft-deleted conflicts).</summary>
    Task HardDeleteAsync(Guid promotionId, CancellationToken ct = default);
}
