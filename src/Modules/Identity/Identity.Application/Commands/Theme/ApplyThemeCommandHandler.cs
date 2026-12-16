using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Theme;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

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
public sealed class ApplyThemeCommandHandler : IRequestHandler<ApplyThemeCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ITenantRepository _tenantRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplyThemeCommandHandler"/> class.
    /// </summary>
    public ApplyThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        ITenantRepository tenantRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _themeRepo = themeRepo;
        _tenantRepo = tenantRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the apply theme operation.
    /// </summary>
    public async Task<Result> Handle(ApplyThemeCommand request, CancellationToken ct)
    {
        // Resolve target tenant: use TenantId from command (system admin drilldown) or current user
        var targetTenantId = request.TargetTenantId ?? _currentUser.TenantId;
        if (!targetTenantId.HasValue)
            return Result.Failure(
                Error.Forbidden(
                    "Theme.NoTenant",
                    "System admins must specify a target tenant or use drilldown context"
                )
            );

        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        // Business rule: cannot apply deprecated themes
        if (theme.DeprecatedAt.HasValue)
            return Result.Failure(
                Error.Validation(
                    "Theme.Deprecated",
                    $"Theme '{request.Slug}' is deprecated. {theme.DeprecationNotice}"
                )
            );

        // Business rule: pricing/edition gating (server-side)
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        if (!isSystemAdmin)
        {
            var tenantTierLevel = await _featureChecker.GetTenantTierLevelAsync(
                targetTenantId.Value,
                ct
            );
            var purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(targetTenantId.Value, ct);

            if (
                !GetThemeMarketplaceQueryHandler.IsThemeAvailable(
                    theme,
                    tenantTierLevel,
                    purchasedIds
                )
            )
            {
                // Not available — check if buyable
                if (GetThemeMarketplaceQueryHandler.IsThemeBuyable(theme))
                    return Result.Failure(
                        Error.Forbidden(
                            "Theme.PurchaseRequired",
                            $"This theme requires purchase ({theme.Price} {theme.PriceCurrency})"
                        )
                    );
                else
                    return Result.Failure(
                        Error.Forbidden(
                            "Theme.EditionRequired",
                            $"This theme requires edition tier {theme.MinTierLevel} or higher"
                        )
                    );
            }
        }
        // System admins bypass all gating — they can apply any theme to any tenant

        Identity.Domain.Entities.Tenant? tenant;
        var requiresCrossTenantReadElevation =
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != targetTenantId.Value;
        using (
            var readScope = requiresCrossTenantReadElevation
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "ApplyThemeCommandHandler.LoadTenantSettings"
                )
                : null
        )
        {
            tenant = await _tenantRepo.GetByIdWithSettingsAsync(targetTenantId.Value, ct)
                ?? await _tenantRepo.GetByIdAsync(targetTenantId.Value, ct);
        }

        if (tenant == null)
            return Result.Failure(Error.NotFound("Tenant.NotFound", "Target tenant not found"));

        // Get tenant settings to apply theme
        var settings = tenant.Settings;
        if (settings == null)
            return Result.Failure(
                Error.NotFound("TenantSettings.NotFound", "Tenant settings not found")
            );

        // Get previous theme slug for audit log
        var previousSlug = await _themeRepo.GetCurrentThemeSlugAsync(targetTenantId.Value, ct);

        // CORE: Validate/sanitize & copy ThemeDataJson → DraftBrandingJson
        var normalizedThemeJson = Validation.BrandingJsonSanitizer.StripEmptyLegacyCustomCss(
            theme.ThemeDataJson
        );
        if (
            !request.MergeWithCurrent
            && (
                string.IsNullOrWhiteSpace(normalizedThemeJson)
                || IsEmptyJsonObject(normalizedThemeJson)
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Selected theme has no configuration data to apply."
            );
        }

        var normalizedDraftJson = Validation.BrandingJsonSanitizer.StripEmptyLegacyCustomCss(
            settings.DraftBrandingJson
        );
        var mergedOrRaw =
            request.MergeWithCurrent && !string.IsNullOrEmpty(normalizedDraftJson)
                ? DeepMergeJson(normalizedDraftJson, normalizedThemeJson)
                : normalizedThemeJson;

        if (string.IsNullOrWhiteSpace(mergedOrRaw) || IsEmptyJsonObject(mergedOrRaw))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Selected theme has no configuration data to apply."
            );
        }

        if (
            Validation.BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                mergedOrRaw,
                nameof(settings.DraftBrandingJson),
                20000,
                v => settings.DraftBrandingJson = v
            ) is
            { } draftErr
        )
        {
            return draftErr;
        }
        settings.AdvanceRowVersion();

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

        using (
            var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "ApplyThemeCommandHandler.IncrementThemeUsageAndSave"
            )
        )
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success();
    }

    private static string DeepMergeJson(string targetJson, string? sourceJson)
    {
        if (string.IsNullOrEmpty(sourceJson))
            return targetJson;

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

    private static bool IsEmptyJsonObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && !doc.RootElement.EnumerateObject().MoveNext();
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
