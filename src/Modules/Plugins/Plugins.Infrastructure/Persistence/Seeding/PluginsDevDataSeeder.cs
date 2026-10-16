using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Plugins module.
/// Seeds Tier 1 (.NET assembly) and Tier 2 (cloud HTTP service) plugin definitions, versions,
/// and tenant installations across clubs.
/// </summary>
public class PluginsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Plugins";
    public int Order => 170;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("PluginsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsDbContext>();

        // ── 1. Plugin Definitions ──
        var matchAnalyzerDefId = Guid.Parse("bbbbbbbb-0001-plug-0000-000000000001");
        var tacticsBoardDefId = Guid.Parse("bbbbbbbb-0001-plug-0000-000000000002");

        var pluginDefs = new[]
        {
            new
            {
                Id = matchAnalyzerDefId,
                Key = "scripe.match-analyzer",
                Name = "Scripe Live Match Heatmap Analyzer",
                NameAr = "محلل الخريطة الحرارية للمباريات الحية",
                Description = "Embedded performance engine calculating high-intensity sprints, ball possession, and positional trial heatmaps",
                DescriptionAr = "محرك أداء مدمج يحسب الركض عالي الكثافة والاستحواذ على الكرة والخرائط الحرارية للمراكز",
                Tier = PluginTier.Tier1,
                Status = PluginStatus.Published,
                Scope = PluginScope.Tenant,
                DeveloperTenantId = (Guid?)DevSeedConstants.ScripeLabsDevProfileId,
                AssemblyName = (string?)"Scripe.Plugins.MatchAnalyzer.dll",
                EntryPointType = (string?)"Scripe.Plugins.MatchAnalyzer.PluginEntry",
                BaseUrl = (string?)null,
                FrontendUrl = (string?)null,
                WebhookUrl = (string?)null,
                ManifestJson = "{\"id\":\"scripe.match-analyzer\",\"version\":\"1.0.0\",\"tier\":\"Tier1\",\"permissions\":[\"tactics.read\",\"venue.read\"]}",
                IconUrl = (string?)"https://cdn.scripe.io/plugins/match-analyzer/icon.png"
            },
            new
            {
                Id = tacticsBoardDefId,
                Key = "scripe.tactics-board-pro",
                Name = "Tactics Board AI Pro",
                NameAr = "لوحة التكتيكات الذكية برو",
                Description = "Cloud-hosted 3D pitch simulation and set-piece strategy assistant",
                DescriptionAr = "محاكاة ثلاثية الأبعاد للملعب ومساعد استراتيجيات الكرات الثابتة",
                Tier = PluginTier.Tier2,
                Status = PluginStatus.Published,
                Scope = PluginScope.Tenant,
                DeveloperTenantId = (Guid?)DevSeedConstants.ScripeLabsDevProfileId,
                AssemblyName = (string?)null,
                EntryPointType = (string?)null,
                BaseUrl = (string?)"https://tactics-board-ai.scripe.io/api",
                FrontendUrl = (string?)"https://tactics-board-ai.scripe.io/embed",
                WebhookUrl = (string?)"https://tactics-board-ai.scripe.io/api/webhooks",
                ManifestJson = "{\"id\":\"scripe.tactics-board-pro\",\"version\":\"1.0.0\",\"tier\":\"Tier2\",\"permissions\":[\"tactics.manage\"]}",
                IconUrl = (string?)"https://cdn.scripe.io/plugins/tactics-board/icon.png"
            }
        };

        foreach (var pd in pluginDefs)
        {
            var existing = await context.PluginDefinitions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == pd.Id, ct);
            if (existing == null)
            {
                var def = new PluginDefinition
                {
                    Id = pd.Id,
                    Key = pd.Key,
                    Name = pd.Name,
                    NameAr = pd.NameAr,
                    Description = pd.Description,
                    DescriptionAr = pd.DescriptionAr,
                    Tier = pd.Tier,
                    Status = pd.Status,
                    Scope = pd.Scope,
                    DeveloperTenantId = pd.DeveloperTenantId,
                    AssemblyName = pd.AssemblyName,
                    EntryPointType = pd.EntryPointType,
                    BaseUrl = pd.BaseUrl,
                    FrontendUrl = pd.FrontendUrl,
                    WebhookUrl = pd.WebhookUrl,
                    ManifestJson = pd.ManifestJson,
                    IconUrl = pd.IconUrl,
                    CreatedAt = DateTime.UtcNow.AddDays(-60)
                };
                await context.PluginDefinitions.AddAsync(def, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 2. Plugin Versions ──
        var matchAnalyzerVerId = Guid.Parse("bbbbbbbb-0002-plug-0000-000000000001");
        var tacticsBoardVerId = Guid.Parse("bbbbbbbb-0002-plug-0000-000000000002");

        var versions = new[]
        {
            new
            {
                Id = matchAnalyzerVerId,
                PluginDefinitionId = matchAnalyzerDefId,
                Version = "1.0.0",
                ReleaseNotes = "Initial stable release of match heatmap analyzer",
                ReleaseNotesAr = "الإصدار الثابت الأول لمحلل الخريطة الحرارية للمباريات",
                ManifestJson = "{\"id\":\"scripe.match-analyzer\",\"version\":\"1.0.0\",\"tier\":\"Tier1\"}",
                IsLatest = true,
                ReleasedAt = DateTime.UtcNow.AddDays(-45)
            },
            new
            {
                Id = tacticsBoardVerId,
                PluginDefinitionId = tacticsBoardDefId,
                Version = "1.0.0",
                ReleaseNotes = "Initial launch of 3D set-piece tactics board",
                ReleaseNotesAr = "الإطلاق الأولي للوحة تكتيكات الكرات الثابتة ثلاثية الأبعاد",
                ManifestJson = "{\"id\":\"scripe.tactics-board-pro\",\"version\":\"1.0.0\",\"tier\":\"Tier2\"}",
                IsLatest = true,
                ReleasedAt = DateTime.UtcNow.AddDays(-50)
            }
        };

        foreach (var pv in versions)
        {
            var existing = await context.PluginVersions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == pv.Id, ct);
            if (existing == null)
            {
                var ver = new PluginVersion
                {
                    Id = pv.Id,
                    PluginDefinitionId = pv.PluginDefinitionId,
                    Version = pv.Version,
                    ReleaseNotes = pv.ReleaseNotes,
                    ReleaseNotesAr = pv.ReleaseNotesAr,
                    ManifestJson = pv.ManifestJson,
                    IsLatest = pv.IsLatest,
                    ReleasedAt = pv.ReleasedAt,
                    CreatedAt = pv.ReleasedAt
                };
                await context.PluginVersions.AddAsync(ver, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 3. Plugin Installations ──
        var installations = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0000-plug-0000-000000000001"),
                PluginDefinitionId = matchAnalyzerDefId,
                PluginVersionId = matchAnalyzerVerId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Status = InstallationStatus.Active,
                InstalledAt = DateTime.UtcNow.AddDays(-20),
                InstalledByUserId = DevSeedConstants.AhlySuperAdminId,
                HealthCheckPassing = true,
                LastHealthCheckAt = (DateTime?)DateTime.UtcNow.AddHours(-1),
                SettingsJson = "{\"trackingFrequency\":\"10Hz\",\"pitchOverlay\":\"NaturalTurf\"}"
            },
            new
            {
                Id = Guid.Parse("33333333-0000-plug-0000-000000000001"),
                PluginDefinitionId = tacticsBoardDefId,
                PluginVersionId = tacticsBoardVerId,
                TenantId = DevSeedConstants.FalconTenantId,
                Status = InstallationStatus.Active,
                InstalledAt = DateTime.UtcNow.AddDays(-15),
                InstalledByUserId = DevSeedConstants.FalconSuperAdminId,
                HealthCheckPassing = true,
                LastHealthCheckAt = (DateTime?)DateTime.UtcNow.AddHours(-2),
                SettingsJson = "{\"courtView\":\"Panoramic\",\"exportFormat\":\"PDF\"}"
            }
        };

        foreach (var pi in installations)
        {
            var existing = await context.PluginInstallations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == pi.Id, ct);
            if (existing == null)
            {
                var inst = new PluginInstallation
                {
                    Id = pi.Id,
                    PluginDefinitionId = pi.PluginDefinitionId,
                    PluginVersionId = pi.PluginVersionId,
                    TenantId = pi.TenantId,
                    Status = pi.Status,
                    InstalledAt = pi.InstalledAt,
                    InstalledByUserId = pi.InstalledByUserId,
                    HealthCheckPassing = pi.HealthCheckPassing,
                    LastHealthCheckAt = pi.LastHealthCheckAt,
                    SettingsJson = pi.SettingsJson,
                    CreatedAt = pi.InstalledAt
                };
                await context.PluginInstallations.AddAsync(inst, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Plugins dev data seeding complete ✅");
    }
}
