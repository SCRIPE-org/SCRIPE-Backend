using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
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
            foreach (var setting in legacySettings)
            {
                context.Entry(setting).State = EntityState.Detached;
            }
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
            foreach (var tenant in legacyTenants)
            {
                context.Entry(tenant).State = EntityState.Detached;
            }
            updatedTenantsCount += legacyTenants.Count;
        }

        var builtInThemes = await context
            .LoginThemes.IgnoreQueryFilters()
            .Where(t => t.IsSystem && !t.IsDeleted && t.ThemeDataJson != null)
            .ToListAsync(ct);
        foreach (var theme in builtInThemes)
        {
            var stripPhosphorLegacyCss = string.Equals(
                theme.Slug,
                "phosphor-green",
                StringComparison.OrdinalIgnoreCase
            );
            var cleaned = StripEmptyCustomCssProperty(
                theme.ThemeDataJson,
                stripBuiltInPhosphorCss: stripPhosphorLegacyCss
            );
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

    private static readonly JsonWriterOptions UnicodePreservingWriterOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private const string LegacyPhosphorCustomCss =
        "input { font-family: VT323, monospace !important; text-transform: uppercase; } button { font-family: VT323, monospace !important; text-transform: uppercase; letter-spacing: 2px; }";

    private static string? StripEmptyCustomCssProperty(
        string? json,
        bool stripBuiltInPhosphorCss = false
    )
    {
        if (
            string.IsNullOrWhiteSpace(json)
            || (
                !json.Contains('\\')
                && !json.Contains("customCss", StringComparison.OrdinalIgnoreCase)
                && !json.Contains("custom_css", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return json;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return json;
            }

            var changed = false;
            var orderedProps = new List<(string Name, JsonElement Value)>();
            var indexByName = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (indexByName.TryGetValue(prop.Name, out var existingIdx))
                {
                    orderedProps[existingIdx] = (prop.Name, prop.Value);
                    changed = true;
                }
                else
                {
                    indexByName[prop.Name] = orderedProps.Count;
                    orderedProps.Add((prop.Name, prop.Value));
                }
            }

            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer, UnicodePreservingWriterOptions))
            {
                writer.WriteStartObject();
                foreach (var (name, val) in orderedProps)
                {
                    if (
                        (
                            name.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                            || name.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                        )
                        && val.ValueKind == JsonValueKind.String
                        && (
                            string.IsNullOrWhiteSpace(val.GetString())
                            || (
                                stripBuiltInPhosphorCss
                                && string.Equals(
                                    val.GetString()?.Trim(),
                                    LegacyPhosphorCustomCss,
                                    StringComparison.Ordinal
                                )
                            )
                        )
                    )
                    {
                        changed = true;
                        continue;
                    }

                    writer.WritePropertyName(name);
                    val.WriteTo(writer);
                }

                writer.WriteEndObject();
            }

            return changed ? Encoding.UTF8.GetString(buffer.WrittenSpan) : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
