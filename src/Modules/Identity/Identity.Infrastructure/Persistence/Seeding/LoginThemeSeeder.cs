using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds built-in login themes for the theme marketplace.
/// Strategy: SEED ONCE (only if LoginThemes table is empty).
/// These are system themes (IsSystem = true) — cannot be deleted by admins.
/// </summary>
public static partial class LoginThemeSeeder
{
    /// <summary>
    /// Seeds built-in login themes when the <c>LoginThemes</c> table is empty.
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
        if (await context.LoginThemes.AnyAsync(ct))
        {
            logger.LogInformation("LoginThemes already seeded — skipping");
            return;
        }

        logger.LogInformation("Seeding built-in login themes...");

        var themes = GetBuiltInThemes();
        await context.LoginThemes.AddRangeAsync(themes, ct);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Count} built-in login themes", themes.Count);
    }

    private static List<LoginTheme> GetBuiltInThemes()
    {
        var now = DateTime.UtcNow;
        var order = 0;
        var themes = new List<LoginTheme>(40);

        AddFreeCoreThemes(themes, ref order, now);
        AddFreeClassicThemes(themes, ref order, now);
        AddStarterVibrantThemes(themes, ref order, now);
        AddStarterEditorialThemes(themes, ref order, now);
        AddProThemesPart1(themes, ref order, now);
        AddProThemesPart2(themes, ref order, now);
        AddEnterpriseCoreThemes(themes, ref order, now);
        AddStandaloneCoreThemes(themes, ref order, now);
        AddAdditionalFreeThemes(themes, ref order, now);
        AddAdditionalStarterPart1(themes, ref order, now);
        AddAdditionalStarterPart2(themes, ref order, now);
        AddAdditionalProPart1(themes, ref order, now);
        AddAdditionalProPart2(themes, ref order, now);
        AddAdditionalEnterpriseThemes(themes, ref order, now);
        AddAdditionalStandaloneThemes(themes, ref order, now);

        return themes;
    }
}
