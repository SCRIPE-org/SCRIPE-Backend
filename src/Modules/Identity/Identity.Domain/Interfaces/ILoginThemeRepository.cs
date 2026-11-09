using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for theme marketplace operations.
/// Handles LoginTheme CRUD, favorites, apply logs, and marketplace queries.
/// All business logic (edition gating, merge mode, usage tracking) lives in command handlers.
/// </summary>
public interface ILoginThemeRepository
{
    // ─── CRUD ──────────────────────────────────────────────

    /// <summary>
    /// Get a theme by its primary key.
    /// </summary>
    Task<LoginTheme?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get a theme by its URL-friendly slug.
    /// </summary>
    Task<LoginTheme?> GetBySlugAsync(string slug, CancellationToken ct = default);

    /// <summary>
    /// Add a new theme to the marketplace.
    /// </summary>
    Task AddAsync(LoginTheme theme, CancellationToken ct = default);

    /// <summary>
    /// Mark a theme entity as modified.
    /// </summary>
    void Update(LoginTheme theme);

    // ─── Marketplace Queries ───────────────────────────────

    /// <summary>
    /// Get paginated marketplace themes with filtering and sorting.
    /// All filtering (category, edition, tags, search, etc.) is done server-side.
    /// </summary>
    Task<(IReadOnlyList<LoginTheme> Items, int TotalCount)> GetMarketplacePagedAsync(
        ThemeMarketplaceFilter filter,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get featured themes for the hero carousel.
    /// Automatically filters out themes with expired FeaturedUntil dates.
    /// </summary>
    Task<IReadOnlyList<LoginTheme>> GetFeaturedAsync(int limit = 6, CancellationToken ct = default);

    /// <summary>
    /// Get most popular themes by usage count.
    /// </summary>
    Task<IReadOnlyList<LoginTheme>> GetPopularAsync(int limit = 10, CancellationToken ct = default);

    /// <summary>
    /// Get newest themes by PublishedAt date.
    /// </summary>
    Task<IReadOnlyList<LoginTheme>> GetNewAsync(int limit = 10, CancellationToken ct = default);

    // ─── Favorites ─────────────────────────────────────────

    /// <summary>
    /// Check if an admin has favorited a specific theme.
    /// </summary>
    Task<bool> IsFavoritedAsync(Guid adminId, Guid themeId, CancellationToken ct = default);

    /// <summary>
    /// Add a favorite entry for an admin-theme pair.
    /// </summary>
    Task AddFavoriteAsync(TenantThemeFavorite favorite, CancellationToken ct = default);

    /// <summary>
    /// Remove a favorite entry for an admin-theme pair.
    /// </summary>
    Task RemoveFavoriteAsync(Guid adminId, Guid themeId, CancellationToken ct = default);

    /// <summary>
    /// Get all theme IDs favorited by a specific admin (for batch enrichment).
    /// </summary>
    Task<IReadOnlyList<Guid>> GetFavoriteThemeIdsAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all favorite themes for an admin with full theme data (paginated).
    /// </summary>
    Task<(IReadOnlyList<LoginTheme> Items, int TotalCount)> GetFavoriteThemesPagedAsync(
        Guid adminId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    // ─── Apply Log ─────────────────────────────────────────

    /// <summary>
    /// Record a theme application event (append-only).
    /// </summary>
    Task AddApplyLogAsync(ThemeApplyLog log, CancellationToken ct = default);

    /// <summary>
    /// Get the most recently applied theme slug for a tenant.
    /// Returns null if no theme has ever been applied.
    /// </summary>
    Task<string?> GetCurrentThemeSlugAsync(Guid tenantId, CancellationToken ct = default);

    // ─── Validation ────────────────────────────────────────

    /// <summary>
    /// Check if a slug is already taken (for create/update validation).
    /// Optionally excludes a specific theme ID (for update scenarios).
    /// </summary>
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId = null, CancellationToken ct = default);

    // ─── Purchases ─────────────────────────────────────────

    /// <summary>
    /// Get all theme IDs that a tenant has purchased (non-refunded).
    /// </summary>
    Task<HashSet<Guid>> GetPurchasedThemeIdsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get a specific purchase record for a tenant + theme combination.
    /// </summary>
    Task<LoginThemePurchase?> GetPurchaseAsync(
        Guid tenantId,
        Guid themeId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Add a new purchase record.
    /// </summary>
    Task AddPurchaseAsync(LoginThemePurchase purchase, CancellationToken ct = default);
}

/// <summary>
/// Filter object for marketplace theme queries.
/// All filtering is performed server-side in the repository.
/// </summary>
public record ThemeMarketplaceFilter
{
    /// <summary>
    /// Full-text search across Name, Description, and Tags.
    /// </summary>
    public string? Search { get; init; }

    /// <summary>
    /// Filter by category (e.g., "corporate", "creative", "minimal").
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Filter by target industry (e.g., "healthcare", "finance").
    /// </summary>
    public string? TargetIndustry { get; init; }

    /// <summary>
    /// Filter by tags (theme must match at least one).
    /// </summary>
    public string[]? Tags { get; init; }

    /// <summary>
    /// Tenant's edition tier level (int). Used for EditionGated theme filtering.
    /// Null = show all themes (no tier-based filtering, e.g. system admin).
    /// </summary>
    public int? TenantTierLevel { get; init; }

    /// <summary>
    /// Filter for free-only themes.
    /// </summary>
    public bool? IsFree { get; init; }

    /// <summary>
    /// Filter for themes with dark mode support.
    /// </summary>
    public bool? HasDarkMode { get; init; }

    /// <summary>
    /// Filter for WCAG-accessible themes.
    /// </summary>
    public bool? HasAccessibility { get; init; }

    /// <summary>
    /// Filter for featured themes only.
    /// </summary>
    public bool? IsFeatured { get; init; }

    /// <summary>
    /// Filter for themes compatible with a specific layout.
    /// </summary>
    public string? CompatibleLayout { get; init; }

    /// <summary>
    /// Sort order: "popular" (default), "newest", "name", "usage", "likes".
    /// </summary>
    public string SortBy { get; init; } = "popular";
}
