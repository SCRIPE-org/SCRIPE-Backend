using System.Text.Json;
using System.Text.Json.Serialization;
using API.Catalog;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace API.Extensions;

/// <summary>
/// Headless CLI extension for discovering, diffing, and reconciling essential platform
/// baseline catalogs (<c>--catalog-discover</c>, <c>--catalog-diff</c>, <c>--catalog-sync</c>).
/// Never executes development data seeders and safely supports Production environments.
/// </summary>
public static class CatalogCliExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    /// <summary>Registers essential catalog discovery, diff, and sync services.</summary>
    public static void RegisterCatalogServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<EssentialCatalogDiscoveryService>();
        builder.Services.AddScoped<EssentialCatalogDiffService>();
        builder.Services.AddScoped<EssentialCatalogSyncService>();
    }

    /// <summary>
    /// Executes DB-free catalog discovery (<c>--catalog-discover</c>) before database initialization.
    /// </summary>
    public static async Task<bool> ExecutePreDbCatalogModeAsync(
        this WebApplication app,
        string[] args
    )
    {
        if (!HasFlag(args, "--catalog-discover"))
        {
            return false;
        }

        try
        {
            using var scope = app.Services.CreateScope();
            var discovery =
                scope.ServiceProvider.GetRequiredService<EssentialCatalogDiscoveryService>();
            var snapshot = discovery.Discover();
            await EmitResultAsync(snapshot, args, () => PrintDiscoverySummary(snapshot));
            Environment.ExitCode = 0;
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"[SCRIPE CATALOG ERROR] {ex.Message}");
            Environment.ExitCode = 1;
        }

        await app.DisposeAsync();
        return true;
    }

    /// <summary>
    /// Executes DB-connected catalog inspection (<c>--catalog-diff</c>) or reconciliation (<c>--catalog-sync</c>).
    /// </summary>
    public static async Task<bool> ExecuteDbCatalogModeAsync(this WebApplication app, string[] args)
    {
        var isDiff = HasFlag(args, "--catalog-diff");
        var isSync = HasFlag(args, "--catalog-sync");
        if (!isDiff && !isSync)
        {
            return false;
        }

        try
        {
            using var scope = app.Services.CreateScope();
            if (isDiff)
            {
                var diff = scope.ServiceProvider.GetRequiredService<EssentialCatalogDiffService>();
                var report = await diff.ComputeDiffAsync(CancellationToken.None);
                await EmitResultAsync(report, args, () => PrintDiffSummary(report));
                Environment.ExitCode = HasFlag(args, "--fail-on-drift") && report.HasDrift ? 1 : 0;
            }
            else
            {
                var sync = scope.ServiceProvider.GetRequiredService<EssentialCatalogSyncService>();
                var pruneOrphans = HasFlag(args, "--prune-orphans");
                var dryRun = HasFlag(args, "--dry-run");
                var report = await sync.SyncAsync(pruneOrphans, dryRun, CancellationToken.None);
                await EmitResultAsync(report, args, () => PrintDiffSummary(report.After));
                Environment.ExitCode = 0;
            }
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"[SCRIPE CATALOG ERROR] {ex.Message}");
            Environment.ExitCode = 1;
        }

        await app.DisposeAsync();
        return true;
    }

    private static bool HasFlag(string[] args, string flag) =>
        Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    private static string? GetArgValue(string[] args, string prefix)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix + "=", StringComparison.OrdinalIgnoreCase))
            {
                return args[i][(prefix.Length + 1)..].Trim();
            }

            if (
                string.Equals(args[i], prefix, StringComparison.OrdinalIgnoreCase)
                && i + 1 < args.Length
            )
            {
                return args[i + 1].Trim();
            }
        }

        return null;
    }

    private static async Task EmitResultAsync<T>(T payload, string[] args, Action printHuman)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var outPath = GetArgValue(args, "--catalog-out");
        if (!string.IsNullOrWhiteSpace(outPath))
        {
            var dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            await File.WriteAllTextAsync(outPath, json);
        }

        if (HasFlag(args, "--json"))
        {
            if (string.IsNullOrWhiteSpace(outPath))
            {
                await Console.Out.WriteLineAsync(json);
            }
        }
        else
        {
            printHuman();
        }
    }

    private static void PrintDiscoverySummary(CatalogSnapshot s)
    {
        Console.WriteLine(
            $"SCRIPE Essential Catalog: Permissions={s.Summary.Permissions} (SCRIPE-Eligible={s.Summary.ScripeInternalEligiblePermissions}, PlatformOnly={s.Summary.PlatformOnlyPermissions}), Features={s.Summary.Features}, Editions={s.Summary.Editions}, Workspaces={s.Summary.Workspaces}, Menus={s.Summary.MenuItems}, Seeders={s.Summary.ModuleSeeders}"
        );
    }

    private static void PrintDiffSummary(CatalogDiffReport r)
    {
        Console.WriteLine(
            $"SCRIPE Catalog Diff ({r.Environment}): HasDrift={r.HasDrift}, TotalChanges={r.TotalChanges}"
        );
        foreach (var d in r.Domains)
        {
            Console.WriteLine(
                $"  {d.Domain, -18} Code={d.CodeCount, -4} DB={d.DbActiveCount, -4} +Missing={d.MissingCount, -3} ~Mod={d.ModifiedCount, -3} >Ren={d.RenamedCount, -3} -Orph={d.OrphanedCount}"
            );
        }
    }
}
