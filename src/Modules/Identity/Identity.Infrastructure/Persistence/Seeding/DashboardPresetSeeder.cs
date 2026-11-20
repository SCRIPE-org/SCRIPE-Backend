using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds built-in dashboard presets.
/// Strategy: SEED ONCE (only if DashboardPresets table is empty).
/// These are system presets (IsSystem = true) — cannot be deleted by admins.
///
/// IMPORTANT: The ThemeDataJson shape MUST match the Settings interface in
/// SCRIPE-Frontend/src/core/providers/settings-provider.tsx exactly.
/// It is a FLAT key-value object — NOT nested.
/// </summary>
public static partial class DashboardPresetSeeder
{
    /// <summary>
    /// Seeds built-in dashboard presets when the <c>DashboardPresets</c> table is empty.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static async Task SeedIfEmptyAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        if (await context.DashboardPresets.AnyAsync(ct))
        {
            logger.LogInformation("DashboardPresets already seeded — skipping");
            return;
        }

        logger.LogInformation("Seeding built-in dashboard presets...");

        var presets = GetBuiltInPresets();
        await context.DashboardPresets.AddRangeAsync(presets, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Count} built-in dashboard presets", presets.Count);
    }

    private static List<DashboardPreset> GetBuiltInPresets()
    {
        var now = DateTime.UtcNow;
        var order = 0;
        var presets = new List<DashboardPreset>(12);

        AddDefaultAndDarkPresets(presets, ref order, now);
        AddMinimalAndCorporatePresets(presets, ref order, now);
        AddEmeraldAndVioletPresets(presets, ref order, now);
        AddAmberAndContrastPresets(presets, ref order, now);
        AddCompactAndCyberpunkPresets(presets, ref order, now);
        AddGoldAndRosePresets(presets, ref order, now);

        return presets;
    }

    private static DashboardPreset Create(
        ref int order,
        DateTime now,
        string name,
        string slug,
        string description,
        string category,
        string accent,
        string tags,
        string themeData
    )
    {
        return new DashboardPreset
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            Description = description,
            Category = category,
            AccentColor = accent,
            TagsJson = tags,
            ThemeDataJson = themeData.Trim(),
            IsSystem = true,
            TenantId = null,
            CreatedByAdminId = null,
            DisplayOrder = order++,
            IsActive = true,
            CreatedAt = now,
        };
    }
}
