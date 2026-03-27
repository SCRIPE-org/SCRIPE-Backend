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
    private readonly ITenantRepository _tenantRepo;

    public GetThemeMarketplaceQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        ITenantRepository tenantRepo)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _tenantRepo = tenantRepo;
    }

    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetThemeMarketplaceQuery request,
        CancellationToken ct)
    {
        // Build filter from query parameters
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
        };

        // Get tenant edition for availability check (server-side business logic)
        string? tenantEdition = null;
        if (_currentUser.TenantId.HasValue)
        {
            var tenant = await _tenantRepo.GetByIdAsync(_currentUser.TenantId.Value, ct);
            tenantEdition = tenant?.EditionName;
        }
        filter = filter with { Edition = tenantEdition };

        var (items, totalCount) = await _themeRepo.GetMarketplacePagedAsync(
            filter, request.Page, request.PageSize, ct);

        // Enrich with per-admin data (server-side — no business logic in frontend)
        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentThemeSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;
        var favoriteSet = new HashSet<Guid>(favoriteIds);

        var cards = items.Select(t => MapToCard(t, favoriteSet, currentThemeSlug, tenantEdition)).ToList();

        return Result.Success(new PagedResult<ThemeCardDto>(cards, totalCount, request.Page, request.PageSize));
    }

    private static ThemeCardDto MapToCard(
        LoginTheme t, HashSet<Guid> favIds, string? currentSlug, string? tenantEdition)
    {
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
            RequiredEdition = t.RequiredEdition,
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
            IsAvailable = IsThemeAvailable(t, tenantEdition),
        };
    }

    private static string[]? DeserializeTags(string? tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson)) return null;
        try { return JsonSerializer.Deserialize<string[]>(tagsJson); }
        catch { return null; }
    }

    private static bool IsThemeAvailable(LoginTheme theme, string? tenantEdition)
    {
        if (theme.IsFree || string.IsNullOrEmpty(theme.RequiredEdition))
            return true;
        if (string.IsNullOrEmpty(tenantEdition))
            return false;
        return GetEditionLevel(tenantEdition) >= GetEditionLevel(theme.RequiredEdition);
    }

    private static int GetEditionLevel(string edition) => edition.ToLower() switch
    {
        "free" => 0, "starter" => 1, "professional" => 2, "enterprise" => 3, _ => 0
    };
}

/// <summary>
/// Get featured themes for the hero carousel.
/// </summary>
public sealed class GetFeaturedThemesQueryHandler
    : IQueryHandler<GetFeaturedThemesQuery, IReadOnlyList<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantRepository _tenantRepo;

    public GetFeaturedThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        ITenantRepository tenantRepo)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _tenantRepo = tenantRepo;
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
        string? edition = null;
        if (_currentUser.TenantId.HasValue)
        {
            var tenant = await _tenantRepo.GetByIdAsync(_currentUser.TenantId.Value, ct);
            edition = tenant?.EditionName;
        }
        var favSet = new HashSet<Guid>(favoriteIds);

        var cards = themes.Select(t => MapToCard(t, favSet, currentSlug, edition))
            .ToList() as IReadOnlyList<ThemeCardDto>;

        return Result.Success(cards);
    }

    private static ThemeCardDto MapToCard(LoginTheme t, HashSet<Guid> favIds, string? currentSlug, string? edition)
    {
        return new ThemeCardDto
        {
            Id = t.Id.ToString(), Slug = t.Slug, Name = t.Name,
            Description = t.Description, Category = t.Category,
            TargetIndustry = t.TargetIndustry,
            ThumbnailImageUrl = t.ThumbnailImageUrl, AccentColor = t.AccentColor,
            Tags = string.IsNullOrWhiteSpace(t.TagsJson) ? null :
                   JsonSerializer.Deserialize<string[]>(t.TagsJson),
            IsFree = t.IsFree, RequiredEdition = t.RequiredEdition,
            IsSystem = t.IsSystem, IsFeatured = t.IsFeatured, IsNew = t.IsNew,
            HasDarkMode = t.HasDarkMode, HasAccessibilityPreset = t.HasAccessibilityPreset,
            HasContentBlocks = t.HasContentBlocks,
            UsageCount = t.UsageCount, LikeCount = t.LikeCount,
            AuthorName = t.AuthorName, Version = t.Version,
            PublishedAt = t.PublishedAt, DeprecationNotice = t.DeprecationNotice,
            IsFavorited = favIds.Contains(t.Id),
            IsApplied = t.Slug == currentSlug,
            IsAvailable = t.IsFree || string.IsNullOrEmpty(t.RequiredEdition) ||
                          string.IsNullOrEmpty(edition) ? t.IsFree :
                          GetEditionLevel(edition) >= GetEditionLevel(t.RequiredEdition),
        };
    }

    private static int GetEditionLevel(string edition) => edition.ToLower() switch
    {
        "free" => 0, "starter" => 1, "professional" => 2, "enterprise" => 3, _ => 0
    };
}

/// <summary>
/// Get full theme detail by slug for preview modal.
/// </summary>
public sealed class GetThemeDetailQueryHandler
    : IQueryHandler<GetThemeDetailQuery, ThemeDetailDto>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantRepository _tenantRepo;

    public GetThemeDetailQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        ITenantRepository tenantRepo)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _tenantRepo = tenantRepo;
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
        string? edition = null;
        if (_currentUser.TenantId.HasValue)
        {
            var tenant = await _tenantRepo.GetByIdAsync(_currentUser.TenantId.Value, ct);
            edition = tenant?.EditionName;
        }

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
            RequiredEdition = theme.RequiredEdition,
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
            IsAvailable = theme.IsFree || string.IsNullOrEmpty(theme.RequiredEdition) ||
                          (!string.IsNullOrEmpty(edition) &&
                           GetEditionLevel(edition) >= GetEditionLevel(theme.RequiredEdition)),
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

    private static int GetEditionLevel(string edition) => edition.ToLower() switch
    {
        "free" => 0, "starter" => 1, "professional" => 2, "enterprise" => 3, _ => 0
    };
}

/// <summary>
/// Get admin's favorited themes.
/// </summary>
public sealed class GetMyFavoriteThemesQueryHandler
    : IQueryHandler<GetMyFavoriteThemesQuery, PagedResult<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;

    public GetMyFavoriteThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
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

        var cards = items.Select(t => new ThemeCardDto
        {
            Id = t.Id.ToString(), Slug = t.Slug, Name = t.Name,
            Description = t.Description, Category = t.Category,
            TargetIndustry = t.TargetIndustry,
            ThumbnailImageUrl = t.ThumbnailImageUrl, AccentColor = t.AccentColor,
            Tags = string.IsNullOrWhiteSpace(t.TagsJson) ? null :
                   JsonSerializer.Deserialize<string[]>(t.TagsJson),
            IsFree = t.IsFree, RequiredEdition = t.RequiredEdition,
            IsSystem = t.IsSystem, IsFeatured = t.IsFeatured, IsNew = t.IsNew,
            HasDarkMode = t.HasDarkMode, HasAccessibilityPreset = t.HasAccessibilityPreset,
            HasContentBlocks = t.HasContentBlocks,
            UsageCount = t.UsageCount, LikeCount = t.LikeCount,
            AuthorName = t.AuthorName, Version = t.Version,
            PublishedAt = t.PublishedAt, DeprecationNotice = t.DeprecationNotice,
            IsFavorited = true, // By definition — these are favorites
            IsApplied = t.Slug == currentSlug,
            IsAvailable = true, // Already filtered server-side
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
            RequiredEdition = request.RequiredEdition,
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
            Id = theme.Id.ToString(), Slug = theme.Slug, Name = theme.Name,
            Description = theme.Description, LongDescription = theme.LongDescription,
            Category = theme.Category, TargetIndustry = theme.TargetIndustry,
            ThumbnailImageUrl = theme.ThumbnailImageUrl, AccentColor = theme.AccentColor,
            Tags = request.Tags, IsFree = theme.IsFree, RequiredEdition = theme.RequiredEdition,
            IsSystem = theme.IsSystem, IsFeatured = theme.IsFeatured, IsNew = theme.IsNew,
            HasDarkMode = theme.HasDarkMode, HasAccessibilityPreset = theme.HasAccessibilityPreset,
            HasContentBlocks = theme.HasContentBlocks,
            UsageCount = 0, LikeCount = 0, AuthorName = theme.AuthorName, Version = theme.Version,
            PublishedAt = theme.PublishedAt, PreviewImageUrl = theme.PreviewImageUrl,
            PreviewDarkImageUrl = theme.PreviewDarkImageUrl,
            Screenshots = request.Screenshots, CompatibleLayouts = theme.CompatibleLayouts,
            ThemeDataJson = theme.ThemeDataJson, ThemeSchemaVersion = theme.ThemeSchemaVersion,
            DisplayOrder = theme.DisplayOrder,
            IsFavorited = false, IsApplied = false, IsAvailable = true,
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
        if (request.RequiredEdition != null) theme.RequiredEdition = request.RequiredEdition;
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

    public ApplyThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        ITenantRepository tenantRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _tenantRepo = tenantRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ApplyThemeCommand request, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue)
            return Result.Failure(Error.Forbidden("Theme.NoTenant", "System admins must target a specific tenant"));

        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure(Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found"));

        // Business rule: cannot apply deprecated themes
        if (theme.DeprecatedAt.HasValue)
            return Result.Failure(Error.Validation("Theme.Deprecated",
                $"Theme '{request.Slug}' is deprecated. {theme.DeprecationNotice}"));

        // Business rule: edition gating (server-side)
        var tenant = await _tenantRepo.GetByIdAsync(_currentUser.TenantId.Value, ct);
        if (tenant == null)
            return Result.Failure(Error.NotFound("Tenant.NotFound", "Current tenant not found"));

        if (!theme.IsFree && !string.IsNullOrEmpty(theme.RequiredEdition))
        {
            var tenantLevel = GetEditionLevel(tenant.EditionName ?? "free");
            var requiredLevel = GetEditionLevel(theme.RequiredEdition);
            if (tenantLevel < requiredLevel)
                return Result.Failure(Error.Forbidden("Theme.EditionRequired",
                    $"This theme requires {theme.RequiredEdition} edition or higher"));
        }

        // Get tenant settings to apply theme
        var settings = tenant.Settings;
        if (settings == null)
            return Result.Failure(Error.NotFound("TenantSettings.NotFound", "Tenant settings not found"));

        // Get previous theme slug for audit log
        var previousSlug = await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct);

        // CORE: Copy ThemeDataJson → DraftBrandingJson
        if (request.MergeWithCurrent && !string.IsNullOrEmpty(settings.DraftBrandingJson))
        {
            // Deep merge: theme tokens over current draft (preserves blocks, a11y, custom CSS)
            settings.DraftBrandingJson = DeepMergeJson(settings.DraftBrandingJson, theme.ThemeDataJson);
        }
        else
        {
            // Full replace: entire draft becomes the theme snapshot
            settings.DraftBrandingJson = theme.ThemeDataJson;
        }

        // Increment usage count (business metric)
        theme.UsageCount++;
        _themeRepo.Update(theme);

        // Record apply log (audit + analytics)
        var applyLog = new ThemeApplyLog
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId.Value,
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

    /// <summary>
    /// Deep merge two JSON objects. Source (theme) values override target (draft),
    /// but target keys not present in source are preserved.
    /// This preserves tenant's custom blocks, accessibility settings, and custom CSS.
    /// </summary>
    private static string DeepMergeJson(string targetJson, string? sourceJson)
    {
        if (string.IsNullOrEmpty(sourceJson)) return targetJson;

        try
        {
            using var targetDoc = JsonDocument.Parse(targetJson);
            using var sourceDoc = JsonDocument.Parse(sourceJson);

            var merged = new Dictionary<string, JsonElement>();

            // Start with all target properties
            foreach (var prop in targetDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            // Override with source properties
            foreach (var prop in sourceDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            return JsonSerializer.Serialize(merged);
        }
        catch
        {
            // If merge fails, fall back to full replace
            return sourceJson!;
        }
    }

    private static int GetEditionLevel(string edition) => edition.ToLower() switch
    {
        "free" => 0, "starter" => 1, "professional" => 2, "enterprise" => 3, _ => 0
    };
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
            RequiredEdition = source.RequiredEdition,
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
            Id = duplicate.Id.ToString(), Slug = duplicate.Slug, Name = duplicate.Name,
            Description = duplicate.Description, LongDescription = duplicate.LongDescription,
            Category = duplicate.Category, ThemeDataJson = duplicate.ThemeDataJson,
            ThemeSchemaVersion = duplicate.ThemeSchemaVersion,
            IsFree = duplicate.IsFree, RequiredEdition = duplicate.RequiredEdition,
            IsSystem = false, HasDarkMode = duplicate.HasDarkMode,
            HasAccessibilityPreset = duplicate.HasAccessibilityPreset,
            HasContentBlocks = duplicate.HasContentBlocks,
            PublishedAt = duplicate.PublishedAt, AuthorName = duplicate.AuthorName,
            Version = duplicate.Version, CompatibleLayouts = duplicate.CompatibleLayouts,
            DisplayOrder = duplicate.DisplayOrder,
            IsFavorited = false, IsApplied = false, IsAvailable = true,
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
