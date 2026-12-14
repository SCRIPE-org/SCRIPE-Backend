using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Legacy <c>RowVersion</c> backfill and built-in <c>LoginTheme</c> normalization helpers for <see cref="IdentityTenantBackfillSeeder"/>.
/// </summary>
public static partial class IdentityTenantBackfillSeeder
{
    private static async Task BackfillMissingRowVersionsAndLegacyThemesAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var updatedSettingsCount = 0;
        var updatedTenantsCount = 0;
        var updatedThemesCount = 0;

        while (true)
        {
            var legacySettings = await context
                .TenantSettings.IgnoreQueryFilters()
                .Where(s => s.RowVersion == null)
                .OrderBy(s => s.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (legacySettings.Count == 0)
            {
                break;
            }

            foreach (var setting in legacySettings)
            {
                setting.AdvanceRowVersion();
            }

            await context.SaveChangesAsync(ct);
            updatedSettingsCount += legacySettings.Count;
        }

        while (true)
        {
            var legacyTenants = await context
                .Tenants.IgnoreQueryFilters()
                .Where(t => t.RowVersion == null)
                .OrderBy(t => t.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (legacyTenants.Count == 0)
            {
                break;
            }

            foreach (var tenant in legacyTenants)
            {
                tenant.AdvanceRowVersion();
            }

            await context.SaveChangesAsync(ct);
            updatedTenantsCount += legacyTenants.Count;
        }

        var builtInThemes = await context
            .LoginThemes.IgnoreQueryFilters()
            .Where(t => t.IsSystem && !t.IsDeleted && t.ThemeDataJson != null)
            .ToListAsync(ct);
        foreach (var theme in builtInThemes)
        {
            var cleaned = StripEmptyCustomCssProperty(theme.ThemeDataJson);
            if (
                cleaned is not null
                && !string.Equals(cleaned, theme.ThemeDataJson, StringComparison.Ordinal)
            )
            {
                theme.ThemeDataJson = cleaned;
                updatedThemesCount++;
            }
        }

        if (updatedThemesCount > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        if (updatedSettingsCount > 0 || updatedTenantsCount > 0 || updatedThemesCount > 0)
        {
            logger.LogInformation(
                "Backfilled Identity customization invariants ({Settings} TenantSettings RowVersions, {Tenants} Tenant RowVersions, {Themes} built-in LoginThemes).",
                updatedSettingsCount,
                updatedTenantsCount,
                updatedThemesCount
            );
        }
    }

    private static string? StripEmptyCustomCssProperty(string? json)
    {
        if (
            string.IsNullOrWhiteSpace(json)
            || !json.Contains("customCss", StringComparison.OrdinalIgnoreCase)
        )
        {
            return json;
        }

        try
        {
            var node = JsonNode.Parse(json);
            if (node is not JsonObject obj)
            {
                return json;
            }

            var changed = false;
            foreach (var key in obj.Select(k => k.Key).ToList())
            {
                if (
                    (
                        key.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                    )
                    && obj[key] is JsonValue val
                    && val.TryGetValue<string>(out var str)
                    && string.IsNullOrWhiteSpace(str)
                )
                {
                    obj.Remove(key);
                    changed = true;
                }
            }

            return changed ? obj.ToJsonString() : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
