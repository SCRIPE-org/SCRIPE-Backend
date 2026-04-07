using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;

// ═══════════════════════════════════════════════════════════
// QUERY HANDLERS
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Get paginated marketplace themes with server-side filtering, sorting, and enrichment.
/// </summary>
public sealed class GetThemeMarketplaceQueryHandler
    : IQueryHandler<GetThemeMarketplaceQuery, PagedResult<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetThemeMarketplaceQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetThemeMarketplaceQuery request,
        CancellationToken ct)
    {
        // Resolve tenant tier level via cross-module interface
        int tenantTierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tenantTierLevel = await _featureChecker.GetTenantTierLevelAsync(_currentUser.TenantId.Value, ct);
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(_currentUser.TenantId.Value, ct);
        }

        // Build filter — show ALL themes (no tier filter) so everyone can browse
        var filter = new ThemeMarketplaceFilter
        {
            Search = request.Search,
            Category = request.Category,
            TargetIndustry = request.TargetIndustry,
            Tags = request.Tags,
            IsFree = request.IsFree,
            HasDarkMode = request.HasDarkMode,
            HasAccessibility = request.HasAccessibility,
            IsFeatured = request.IsFeatured,
            CompatibleLayout = request.CompatibleLayout,
            SortBy = request.SortBy,
            // Don't filter by tier — show everything (Shopify model: browse all, gate on apply)
        };

        var (items, totalCount) = await _themeRepo.GetMarketplacePagedAsync(
            filter, request.Page, request.PageSize, ct);

        // Enrich with per-admin data
        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentThemeSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;
        var favoriteSet = new HashSet<Guid>(favoriteIds);

        var cards = items.Select(t => MapToCard(t, favoriteSet, currentThemeSlug, tenantTierLevel, purchasedIds, isSystemAdmin)).ToList();

        return Result.Success(new PagedResult<ThemeCardDto>(cards, totalCount, request.Page, request.PageSize));
    }

    internal static ThemeCardDto MapToCard(
        LoginTheme t, HashSet<Guid> favIds, string? currentSlug,
        int tenantTierLevel, HashSet<Guid> purchasedIds, bool isSystemAdmin)
    {
        var isPurchased = purchasedIds.Contains(t.Id);
        var isIncluded = t.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated
            && tenantTierLevel >= t.MinTierLevel;
        var isAvailable = isSystemAdmin || IsThemeAvailable(t, tenantTierLevel, purchasedIds);
        var isBuyable = !isAvailable && IsThemeBuyable(t);

        return new ThemeCardDto
        {
            Id = t.Id.ToString(),
            Slug = t.Slug,
            Name = t.Name,
            Description = t.Description,
            Category = t.Category,
            TargetIndustry = t.TargetIndustry,
            ThumbnailImageUrl = t.ThumbnailImageUrl,
            AccentColor = t.AccentColor,
            Tags = DeserializeTags(t.TagsJson),
            IsFree = t.IsFree,
            PricingType = t.PricingType.ToString(),
            MinTierLevel = t.MinTierLevel,
            IsAlsoBuyable = t.IsAlsoBuyable,
            Price = t.Price,
            PriceCurrency = t.PriceCurrency,
            IsSystem = t.IsSystem,
            IsFeatured = t.IsFeatured,
            IsNew = t.IsNew,
            HasDarkMode = t.HasDarkMode,
            HasAccessibilityPreset = t.HasAccessibilityPreset,
            HasContentBlocks = t.HasContentBlocks,
            UsageCount = t.UsageCount,
            LikeCount = t.LikeCount,
            AuthorName = t.AuthorName,
            Version = t.Version,
            PublishedAt = t.PublishedAt,
            DeprecationNotice = t.DeprecationNotice,
            // Server-side enrichment
            IsFavorited = favIds.Contains(t.Id),
            IsApplied = t.Slug == currentSlug,
            IsAvailable = isAvailable,
            IsBuyable = isBuyable,
            IsPurchased = isPurchased,
            IsIncluded = isIncluded,
        };
    }

    private static string[]? DeserializeTags(string? tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson)) return null;
        try { return JsonSerializer.Deserialize<string[]>(tagsJson); }
        catch { return null; }
    }

    internal static bool IsThemeAvailable(LoginTheme theme, int tenantTierLevel, HashSet<Guid> purchasedIds)
    {
        // Purchased themes are always available
        if (purchasedIds.Contains(theme.Id))
            return true;

        return theme.PricingType switch
        {
            Identity.Domain.Enums.ThemePricingType.Free => true,
            Identity.Domain.Enums.ThemePricingType.EditionGated => tenantTierLevel >= theme.MinTierLevel,
            Identity.Domain.Enums.ThemePricingType.StandaloneOnly => false, // Must purchase
            _ => false,
        };
    }

    internal static bool IsThemeBuyable(LoginTheme theme)
    {
        return theme.PricingType == Identity.Domain.Enums.ThemePricingType.StandaloneOnly
            || (theme.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated && theme.IsAlsoBuyable);
    }
}

/// <summary>
/// Get featured themes for the hero carousel.
/// </summary>
public sealed class GetFeaturedThemesQueryHandler
    : IQueryHandler<GetFeaturedThemesQuery, IReadOnlyList<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetFeaturedThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<IReadOnlyList<ThemeCardDto>>> Handle(
        GetFeaturedThemesQuery request,
        CancellationToken ct)
    {
        var themes = await _themeRepo.GetFeaturedAsync(request.Limit, ct);

        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;

        int tierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tierLevel = await _featureChecker.GetTenantTierLevelAsync(_currentUser.TenantId.Value, ct);
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(_currentUser.TenantId.Value, ct);
        }

        var favSet = new HashSet<Guid>(favoriteIds);
        var cards = themes.Select(t =>
            GetThemeMarketplaceQueryHandler.MapToCard(t, favSet, currentSlug, tierLevel, purchasedIds, isSystemAdmin))
            .ToList() as IReadOnlyList<ThemeCardDto>;

        return Result.Success(cards);
    }
}

/// <summary>
/// Get full theme detail by slug for preview modal.
/// </summary>
public sealed class GetThemeDetailQueryHandler
    : IQueryHandler<GetThemeDetailQuery, ThemeDetailDto>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetThemeDetailQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<ThemeDetailDto>> Handle(GetThemeDetailQuery request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure<ThemeDetailDto>(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;

        int tierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tierLevel = await _featureChecker.GetTenantTierLevelAsync(_currentUser.TenantId.Value, ct);
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(_currentUser.TenantId.Value, ct);
        }

        var isPurchased = purchasedIds.Contains(theme.Id);
        var isIncluded = theme.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated
            && tierLevel >= theme.MinTierLevel;
        var isAvailable = isSystemAdmin || GetThemeMarketplaceQueryHandler.IsThemeAvailable(theme, tierLevel, purchasedIds);
        var isBuyable = !isAvailable && GetThemeMarketplaceQueryHandler.IsThemeBuyable(theme);

        return Result.Success(new ThemeDetailDto
        {
            Id = theme.Id.ToString(),
            Slug = theme.Slug,
            Name = theme.Name,
            Description = theme.Description,
            LongDescription = theme.LongDescription,
            Category = theme.Category,
            TargetIndustry = theme.TargetIndustry,
            ThumbnailImageUrl = theme.ThumbnailImageUrl,
            AccentColor = theme.AccentColor,
            Tags = string.IsNullOrWhiteSpace(theme.TagsJson) ? null :
                   JsonSerializer.Deserialize<string[]>(theme.TagsJson),
            IsFree = theme.IsFree,
            PricingType = theme.PricingType.ToString(),
            MinTierLevel = theme.MinTierLevel,
            IsAlsoBuyable = theme.IsAlsoBuyable,
            Price = theme.Price,
            PriceCurrency = theme.PriceCurrency,
            IsSystem = theme.IsSystem,
            IsFeatured = theme.IsFeatured,
            IsNew = theme.IsNew,
            HasDarkMode = theme.HasDarkMode,
            HasAccessibilityPreset = theme.HasAccessibilityPreset,
            HasContentBlocks = theme.HasContentBlocks,
            UsageCount = theme.UsageCount,
            LikeCount = theme.LikeCount,
            AuthorName = theme.AuthorName,
            Version = theme.Version,
            PublishedAt = theme.PublishedAt,
            DeprecationNotice = theme.DeprecationNotice,
            IsFavorited = favoriteIds.Contains(theme.Id),
            IsApplied = theme.Slug == currentSlug,
            IsAvailable = isAvailable,
            IsBuyable = isBuyable,
            IsPurchased = isPurchased,
            IsIncluded = isIncluded,
            // Detail-only fields
            PreviewImageUrl = theme.PreviewImageUrl,
            PreviewDarkImageUrl = theme.PreviewDarkImageUrl,
            Screenshots = string.IsNullOrWhiteSpace(theme.ScreenshotsJson) ? null :
                          JsonSerializer.Deserialize<string[]>(theme.ScreenshotsJson),
            CompatibleLayouts = theme.CompatibleLayouts,
            ThemeDataJson = theme.ThemeDataJson,
            ThemeSchemaVersion = theme.ThemeSchemaVersion,
            ReplacedBySlug = theme.ReplacedBySlug,
            DisplayOrder = theme.DisplayOrder,
        });
    }
}

/// <summary>
/// Get admin's favorited themes.
/// </summary>
public sealed class GetMyFavoriteThemesQueryHandler
    : IQueryHandler<GetMyFavoriteThemesQuery, PagedResult<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetMyFavoriteThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetMyFavoriteThemesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _themeRepo.GetFavoriteThemesPagedAsync(
            _currentUser.Id!.Value, request.Page, request.PageSize, ct);

        var currentSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;

        int tierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tierLevel = await _featureChecker.GetTenantTierLevelAsync(_currentUser.TenantId.Value, ct);
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(_currentUser.TenantId.Value, ct);
        }

        var favSet = new HashSet<Guid>(items.Select(t => t.Id));
        var cards = items.Select(t =>
        {
            var card = GetThemeMarketplaceQueryHandler.MapToCard(t, favSet, currentSlug, tierLevel, purchasedIds, isSystemAdmin);
            return card with { IsFavorited = true }; // Override — these are favorites by definition
        }).ToList();

        return Result.Success(new PagedResult<ThemeCardDto>(cards, totalCount, request.Page, request.PageSize));
    }
}

// ═══════════════════════════════════════════════════════════
// COMMAND HANDLERS
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Create a new theme in the marketplace.
/// All business rules enforced server-side.
/// </summary>
public sealed class CreateThemeCommandHandler
    : ICommandHandler<CreateThemeCommand, ThemeDetailDto>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public CreateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ThemeDetailDto>> Handle(CreateThemeCommand request, CancellationToken ct)
    {
        // Server-side validation: slug uniqueness
        if (await _themeRepo.SlugExistsAsync(request.Slug, ct: ct))
            return Result.Failure<ThemeDetailDto>(Error.Conflict("Theme.SlugExists",
                $"A theme with slug '{request.Slug}' already exists"));

        // Server-side validation: slug format
        if (!IsValidSlug(request.Slug))
            return Result.Failure<ThemeDetailDto>(Error.Validation("Theme.InvalidSlug",
                "Slug must be lowercase, alphanumeric with hyphens only"));

        // Server-side validation: pricing type enum
        if (!Enum.TryParse<Identity.Domain.Enums.ThemePricingType>(request.PricingType, true, out var pricingType))
            return Result.Failure<ThemeDetailDto>(Error.Validation("Theme.InvalidPricingType",
                $"Invalid pricing type '{request.PricingType}'. Valid values: Free, EditionGated, StandaloneOnly"));

        var theme = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Slug = request.Slug.ToLower().Trim(),
            Description = request.Description,
            LongDescription = request.LongDescription,
            AuthorName = request.AuthorName,
            Version = request.Version ?? "1.0.0",
            Category = request.Category,
            TargetIndustry = request.TargetIndustry,
            TagsJson = request.Tags != null ? JsonSerializer.Serialize(request.Tags) : null,
            PreviewImageUrl = request.PreviewImageUrl,
            PreviewDarkImageUrl = request.PreviewDarkImageUrl,
            ThumbnailImageUrl = request.ThumbnailImageUrl,
            ScreenshotsJson = request.Screenshots != null ? JsonSerializer.Serialize(request.Screenshots) : null,
            AccentColor = request.AccentColor,
            ThemeDataJson = request.ThemeDataJson,
            ThemeSchemaVersion = request.ThemeSchemaVersion,
            IsFree = request.IsFree,
            PricingType = pricingType,
            MinTierLevel = request.MinTierLevel,
            IsAlsoBuyable = request.IsAlsoBuyable,
            Price = request.Price,
            PriceCurrency = request.PriceCurrency,
            DisplayOrder = request.DisplayOrder,
            IsFeatured = request.IsFeatured,
            FeaturedUntil = request.FeaturedUntil,
            IsNew = request.IsNew,
            CompatibleLayouts = request.CompatibleLayouts,
            HasDarkMode = request.HasDarkMode,
            HasAccessibilityPreset = request.HasAccessibilityPreset,
            HasContentBlocks = request.HasContentBlocks,
            IsSystem = request.IsSystem,
            IsActive = true,
            PublishedAt = DateTime.UtcNow,
        };

        await _themeRepo.AddAsync(theme, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new ThemeDetailDto
        {
            Id = theme.Id.ToString(),
            Slug = theme.Slug,
            Name = theme.Name,
            Description = theme.Description,
            LongDescription = theme.LongDescription,
            Category = theme.Category,
            TargetIndustry = theme.TargetIndustry,
            ThumbnailImageUrl = theme.ThumbnailImageUrl,
            AccentColor = theme.AccentColor,
            Tags = request.Tags,
            IsFree = theme.IsFree,
            PricingType = theme.PricingType.ToString(),
            MinTierLevel = theme.MinTierLevel,
            IsAlsoBuyable = theme.IsAlsoBuyable,
            Price = theme.Price,
            PriceCurrency = theme.PriceCurrency,
            IsSystem = theme.IsSystem,
            IsFeatured = theme.IsFeatured,
            IsNew = theme.IsNew,
            HasDarkMode = theme.HasDarkMode,
            HasAccessibilityPreset = theme.HasAccessibilityPreset,
            HasContentBlocks = theme.HasContentBlocks,
            UsageCount = 0,
            LikeCount = 0,
            AuthorName = theme.AuthorName,
            Version = theme.Version,
            PublishedAt = theme.PublishedAt,
            PreviewImageUrl = theme.PreviewImageUrl,
            PreviewDarkImageUrl = theme.PreviewDarkImageUrl,
            Screenshots = request.Screenshots,
            CompatibleLayouts = theme.CompatibleLayouts,
            ThemeDataJson = theme.ThemeDataJson,
            ThemeSchemaVersion = theme.ThemeSchemaVersion,
            DisplayOrder = theme.DisplayOrder,
            IsFavorited = false,
            IsApplied = false,
            IsAvailable = true,
        });
    }

    private static bool IsValidSlug(string slug) =>
        System.Text.RegularExpressions.Regex.IsMatch(slug, @"^[a-z0-9]+(-[a-z0-9]+)*$");
}

/// <summary>
/// Update an existing theme. Partial update — only non-null fields are updated.
/// </summary>
public sealed class UpdateThemeCommandHandler
    : ICommandHandler<UpdateThemeCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public UpdateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdateThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        // Partial update — only non-null fields
        if (request.Name != null) theme.Name = request.Name;
        if (request.Description != null) theme.Description = request.Description;
        if (request.LongDescription != null) theme.LongDescription = request.LongDescription;
        if (request.AuthorName != null) theme.AuthorName = request.AuthorName;
        if (request.Version != null) theme.Version = request.Version;
        if (request.Category != null) theme.Category = request.Category;
        if (request.TargetIndustry != null) theme.TargetIndustry = request.TargetIndustry;
        if (request.Tags != null) theme.TagsJson = JsonSerializer.Serialize(request.Tags);
        if (request.PreviewImageUrl != null) theme.PreviewImageUrl = request.PreviewImageUrl;
        if (request.PreviewDarkImageUrl != null) theme.PreviewDarkImageUrl = request.PreviewDarkImageUrl;
        if (request.ThumbnailImageUrl != null) theme.ThumbnailImageUrl = request.ThumbnailImageUrl;
        if (request.Screenshots != null) theme.ScreenshotsJson = JsonSerializer.Serialize(request.Screenshots);
        if (request.AccentColor != null) theme.AccentColor = request.AccentColor;
        if (request.ThemeDataJson != null) theme.ThemeDataJson = request.ThemeDataJson;
        if (request.ThemeSchemaVersion.HasValue) theme.ThemeSchemaVersion = request.ThemeSchemaVersion.Value;
        if (request.IsFree.HasValue) theme.IsFree = request.IsFree.Value;
        if (request.PricingType != null)
        {
            if (!Enum.TryParse<Identity.Domain.Enums.ThemePricingType>(request.PricingType, true, out var parsedPricing))
                return Result.Failure(Error.Validation("Theme.InvalidPricingType",
                    $"Invalid pricing type '{request.PricingType}'. Valid values: Free, EditionGated, StandaloneOnly"));
            theme.PricingType = parsedPricing;
        }
        if (request.MinTierLevel.HasValue) theme.MinTierLevel = request.MinTierLevel.Value;
        if (request.IsAlsoBuyable.HasValue) theme.IsAlsoBuyable = request.IsAlsoBuyable.Value;
        if (request.Price.HasValue) theme.Price = request.Price.Value;
        if (request.PriceCurrency != null) theme.PriceCurrency = request.PriceCurrency;
        if (request.DisplayOrder.HasValue) theme.DisplayOrder = request.DisplayOrder.Value;
        if (request.IsFeatured.HasValue) theme.IsFeatured = request.IsFeatured.Value;
        if (request.FeaturedUntil.HasValue) theme.FeaturedUntil = request.FeaturedUntil.Value;
        if (request.IsNew.HasValue) theme.IsNew = request.IsNew.Value;
        if (request.CompatibleLayouts != null) theme.CompatibleLayouts = request.CompatibleLayouts;
        if (request.HasDarkMode.HasValue) theme.HasDarkMode = request.HasDarkMode.Value;
        if (request.HasAccessibilityPreset.HasValue) theme.HasAccessibilityPreset = request.HasAccessibilityPreset.Value;
        if (request.HasContentBlocks.HasValue) theme.HasContentBlocks = request.HasContentBlocks.Value;
        if (request.IsSystem.HasValue) theme.IsSystem = request.IsSystem.Value;

        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Soft-delete a theme. System themes cannot be deleted.
/// </summary>
public sealed class DeleteThemeCommandHandler
    : ICommandHandler<DeleteThemeCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public DeleteThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        // Business rule: system themes cannot be deleted
        if (theme.IsSystem)
            return Result.Failure(Error.Forbidden("Theme.SystemProtected",
                "System themes cannot be deleted"));

        theme.IsActive = false;
        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Deprecate a theme with a notice and optional replacement.
/// </summary>
public sealed class DeprecateThemeCommandHandler
    : ICommandHandler<DeprecateThemeCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public DeprecateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeprecateThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        // Validate replacement slug exists if provided
        if (!string.IsNullOrEmpty(request.ReplacedBySlug))
        {
            var replacement = await _themeRepo.GetBySlugAsync(request.ReplacedBySlug, ct);
            if (replacement == null || !replacement.IsActive)
                return Result.Failure(Error.Validation("Theme.InvalidReplacement",
                    $"Replacement theme '{request.ReplacedBySlug}' not found"));
        }

        theme.DeprecatedAt = DateTime.UtcNow;
        theme.DeprecationNotice = request.DeprecationNotice;
        theme.ReplacedBySlug = request.ReplacedBySlug;

        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Apply a theme to the current tenant's draft branding.
/// CORE BUSINESS LOGIC:
/// 1. Validates edition permission (server-side)
/// 2. Validates theme is not deprecated (server-side)
/// 3. Copies ThemeDataJson → DraftBrandingJson (full replace or deep merge)
/// 4. Records apply log entry
/// 5. Increments usage count
/// Does NOT auto-publish — tenant must still click Publish.
/// </summary>
public sealed class ApplyThemeCommandHandler
    : ICommandHandler<ApplyThemeCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ITenantRepository _tenantRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;

    public ApplyThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        ITenantRepository tenantRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        IFeatureChecker featureChecker)
    {
        _themeRepo = themeRepo;
        _tenantRepo = tenantRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
    }

    public async Task<Result> Handle(ApplyThemeCommand request, CancellationToken ct)
    {
        // Resolve target tenant: use TenantId from command (system admin drilldown) or current user
        var targetTenantId = request.TargetTenantId ?? _currentUser.TenantId;
        if (!targetTenantId.HasValue)
            return Result.Failure(Error.Forbidden("Theme.NoTenant",
                "System admins must specify a target tenant or use drilldown context"));

        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        // Business rule: cannot apply deprecated themes
        if (theme.DeprecatedAt.HasValue)
            return Result.Failure(Error.Validation("Theme.Deprecated",
                $"Theme '{request.Slug}' is deprecated. {theme.DeprecationNotice}"));

        // Business rule: pricing/edition gating (server-side)
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        if (!isSystemAdmin)
        {
            var tenantTierLevel = await _featureChecker.GetTenantTierLevelAsync(targetTenantId.Value, ct);
            var purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(targetTenantId.Value, ct);

            if (!GetThemeMarketplaceQueryHandler.IsThemeAvailable(theme, tenantTierLevel, purchasedIds))
            {
                // Not available — check if buyable
                if (GetThemeMarketplaceQueryHandler.IsThemeBuyable(theme))
                    return Result.Failure(Error.Forbidden("Theme.PurchaseRequired",
                        $"This theme requires purchase ({theme.Price} {theme.PriceCurrency})"));
                else
                    return Result.Failure(Error.Forbidden("Theme.EditionRequired",
                        $"This theme requires edition tier {theme.MinTierLevel} or higher"));
            }
        }
        // System admins bypass all gating — they can apply any theme to any tenant

        var tenant = await _tenantRepo.GetByIdAsync(targetTenantId.Value, ct);
        if (tenant == null)
            return Result.Failure(Error.NotFound("Tenant.NotFound", "Target tenant not found"));

        // Get tenant settings to apply theme
        var settings = tenant.Settings;
        if (settings == null)
            return Result.Failure(Error.NotFound("TenantSettings.NotFound", "Tenant settings not found"));

        // Get previous theme slug for audit log
        var previousSlug = await _themeRepo.GetCurrentThemeSlugAsync(targetTenantId.Value, ct);

        // CORE: Copy ThemeDataJson → DraftBrandingJson
        if (request.MergeWithCurrent && !string.IsNullOrEmpty(settings.DraftBrandingJson))
        {
            settings.DraftBrandingJson = DeepMergeJson(settings.DraftBrandingJson, theme.ThemeDataJson);
        }
        else
        {
            settings.DraftBrandingJson = theme.ThemeDataJson;
        }

        // Increment usage count (business metric)
        theme.UsageCount++;
        _themeRepo.Update(theme);

        // Record apply log (audit + analytics)
        var applyLog = new ThemeApplyLog
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenantId.Value,
            AdminId = _currentUser.Id!.Value,
            LoginThemeId = theme.Id,
            ThemeSlug = theme.Slug,
            AppliedAt = DateTime.UtcNow,
            PreviousThemeSlug = previousSlug,
            WasPublished = false,
            MergeMode = request.MergeWithCurrent,
        };
        await _themeRepo.AddApplyLogAsync(applyLog, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static string DeepMergeJson(string targetJson, string? sourceJson)
    {
        if (string.IsNullOrEmpty(sourceJson)) return targetJson;

        try
        {
            using var targetDoc = JsonDocument.Parse(targetJson);
            using var sourceDoc = JsonDocument.Parse(sourceJson);

            var merged = new Dictionary<string, JsonElement>();

            foreach (var prop in targetDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            foreach (var prop in sourceDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            return JsonSerializer.Serialize(merged);
        }
        catch
        {
            return sourceJson!;
        }
    }
}

/// <summary>
/// Toggle favorite on a theme. Atomically updates LikeCount.
/// </summary>
public sealed class ToggleThemeFavoriteCommandHandler
    : ICommandHandler<ToggleThemeFavoriteCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ToggleThemeFavoriteCommandHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ToggleThemeFavoriteCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        var isFavorited = await _themeRepo.IsFavoritedAsync(_currentUser.Id!.Value, theme.Id, ct);

        if (isFavorited)
        {
            // Remove favorite + decrement LikeCount
            await _themeRepo.RemoveFavoriteAsync(_currentUser.Id!.Value, theme.Id, ct);
            theme.LikeCount = Math.Max(0, theme.LikeCount - 1);
        }
        else
        {
            // Add favorite + increment LikeCount
            var favorite = new TenantThemeFavorite
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId ?? Guid.Empty,
                AdminId = _currentUser.Id!.Value,
                LoginThemeId = theme.Id,
                FavoritedAt = DateTime.UtcNow,
            };
            await _themeRepo.AddFavoriteAsync(favorite, ct);
            theme.LikeCount++;
        }

        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Duplicate a theme with a new slug (for creating variants).
/// </summary>
public sealed class DuplicateThemeCommandHandler
    : ICommandHandler<DuplicateThemeCommand, ThemeDetailDto>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public DuplicateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ThemeDetailDto>> Handle(DuplicateThemeCommand request, CancellationToken ct)
    {
        var source = await _themeRepo.GetBySlugAsync(request.SourceSlug, ct);
        if (source == null)
            return Result.Failure<ThemeDetailDto>(Error.NotFound("Theme.NotFound",
                $"Source theme '{request.SourceSlug}' not found"));

        if (await _themeRepo.SlugExistsAsync(request.NewSlug, ct: ct))
            return Result.Failure<ThemeDetailDto>(Error.Conflict("Theme.SlugExists",
                $"A theme with slug '{request.NewSlug}' already exists"));

        var duplicate = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = request.NewName,
            Slug = request.NewSlug.ToLower().Trim(),
            Description = source.Description,
            LongDescription = source.LongDescription,
            AuthorName = source.AuthorName,
            Version = "1.0.0",
            Category = source.Category,
            TargetIndustry = source.TargetIndustry,
            TagsJson = source.TagsJson,
            PreviewImageUrl = source.PreviewImageUrl,
            PreviewDarkImageUrl = source.PreviewDarkImageUrl,
            ThumbnailImageUrl = source.ThumbnailImageUrl,
            ScreenshotsJson = source.ScreenshotsJson,
            AccentColor = source.AccentColor,
            ThemeDataJson = source.ThemeDataJson,
            ThemeSchemaVersion = source.ThemeSchemaVersion,
            IsFree = source.IsFree,
            PricingType = source.PricingType,
            MinTierLevel = source.MinTierLevel,
            IsAlsoBuyable = source.IsAlsoBuyable,
            Price = source.Price,
            PriceCurrency = source.PriceCurrency,
            DisplayOrder = source.DisplayOrder + 1,
            CompatibleLayouts = source.CompatibleLayouts,
            HasDarkMode = source.HasDarkMode,
            HasAccessibilityPreset = source.HasAccessibilityPreset,
            HasContentBlocks = source.HasContentBlocks,
            IsSystem = false, // Duplicates are never system themes
            IsActive = true,
            PublishedAt = DateTime.UtcNow,
        };

        await _themeRepo.AddAsync(duplicate, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new ThemeDetailDto
        {
            Id = duplicate.Id.ToString(),
            Slug = duplicate.Slug,
            Name = duplicate.Name,
            Description = duplicate.Description,
            LongDescription = duplicate.LongDescription,
            Category = duplicate.Category,
            ThemeDataJson = duplicate.ThemeDataJson,
            ThemeSchemaVersion = duplicate.ThemeSchemaVersion,
            IsFree = duplicate.IsFree,
            PricingType = duplicate.PricingType.ToString(),
            MinTierLevel = duplicate.MinTierLevel,
            IsAlsoBuyable = duplicate.IsAlsoBuyable,
            Price = duplicate.Price,
            PriceCurrency = duplicate.PriceCurrency,
            IsSystem = false,
            HasDarkMode = duplicate.HasDarkMode,
            HasAccessibilityPreset = duplicate.HasAccessibilityPreset,
            HasContentBlocks = duplicate.HasContentBlocks,
            PublishedAt = duplicate.PublishedAt,
            AuthorName = duplicate.AuthorName,
            Version = duplicate.Version,
            CompatibleLayouts = duplicate.CompatibleLayouts,
            DisplayOrder = duplicate.DisplayOrder,
            IsFavorited = false,
            IsApplied = false,
            IsAvailable = true,
        });
    }
}

/// <summary>
/// Bulk reorder themes in the marketplace gallery.
/// </summary>
public sealed class ReorderThemesCommandHandler
    : ICommandHandler<ReorderThemesCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ReorderThemesCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ReorderThemesCommand request, CancellationToken ct)
    {
        foreach (var (slug, order) in request.SlugToDisplayOrder)
        {
            var theme = await _themeRepo.GetBySlugAsync(slug, ct);
            if (theme != null)
            {
                theme.DisplayOrder = order;
                _themeRepo.Update(theme);
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
