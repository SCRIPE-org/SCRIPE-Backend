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

        // ── 4. Plugin Permission Grants ──
        var ahlyInstId = Guid.Parse("11111111-0000-plug-0000-000000000001");
        var falconInstId = Guid.Parse("33333333-0000-plug-0000-000000000001");

        var grants = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0003-plug-0000-000000000001"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Permission = "tactics.read",
                GrantedByUserId = DevSeedConstants.AhlySuperAdminId
            },
            new
            {
                Id = Guid.Parse("11111111-0003-plug-0000-000000000002"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Permission = "venue.read",
                GrantedByUserId = DevSeedConstants.AhlySuperAdminId
            },
            new
            {
                Id = Guid.Parse("33333333-0003-plug-0000-000000000001"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                Permission = "tactics.manage",
                GrantedByUserId = DevSeedConstants.FalconSuperAdminId
            }
        };

        foreach (var g in grants)
        {
            var existing = await context.PluginPermissionGrants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == g.Id, ct);
            if (existing == null)
            {
                var grant = new PluginPermissionGrant
                {
                    Id = g.Id,
                    PluginInstallationId = g.PluginInstallationId,
                    TenantId = g.TenantId,
                    Permission = g.Permission,
                    GrantedByUserId = g.GrantedByUserId,
                    CreatedAt = DateTime.UtcNow.AddDays(-15)
                };
                await context.PluginPermissionGrants.AddAsync(grant, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 5. Plugin API Keys ──
        var apiKeys = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0004-plug-0000-000000000001"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                KeyPrefix = "pk_live_ahly",
                KeyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                IsActive = true,
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1),
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-30)
            },
            new
            {
                Id = Guid.Parse("33333333-0004-plug-0000-000000000001"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                KeyPrefix = "pk_live_falcon",
                KeyHash = "ca978112ca1bbdcafac231b39a23dc4da786eff8147c4e72b9807785afee48bb",
                IsActive = true,
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1),
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-12)
            }
        };

        foreach (var k in apiKeys)
        {
            var existing = await context.PluginApiKeys.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == k.Id, ct);
            if (existing == null)
            {
                var apiKey = new PluginApiKey
                {
                    Id = k.Id,
                    PluginInstallationId = k.PluginInstallationId,
                    TenantId = k.TenantId,
                    KeyPrefix = k.KeyPrefix,
                    KeyHash = k.KeyHash,
                    IsActive = k.IsActive,
                    ExpiresAt = k.ExpiresAt,
                    LastUsedAt = k.LastUsedAt,
                    CreatedAt = DateTime.UtcNow.AddDays(-15)
                };
                await context.PluginApiKeys.AddAsync(apiKey, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 6. Plugin Data Stores ──
        var dataStores = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0005-plug-0000-000000000001"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Namespace = "analytics.config",
                Key = "heatmap_palette",
                ValueJson = "{\"palette\":\"turbo\",\"blurRadius\":15,\"intensity\":0.85,\"resolution\":\"high\"}",
                ValueSizeBytes = 82L
            },
            new
            {
                Id = Guid.Parse("33333333-0005-plug-0000-000000000001"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                Namespace = "tactics.drawings",
                Key = "default_preset",
                ValueJson = "{\"formation\":\"4-3-3\",\"lineThickness\":2,\"arrowStyle\":\"curved\",\"colorScheme\":\"contrast\"}",
                ValueSizeBytes = 94L
            }
        };

        foreach (var ds in dataStores)
        {
            var existing = await context.PluginDataStores.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == ds.Id, ct);
            if (existing == null)
            {
                var dataStore = new PluginDataStore
                {
                    Id = ds.Id,
                    PluginInstallationId = ds.PluginInstallationId,
                    TenantId = ds.TenantId,
                    Namespace = ds.Namespace,
                    Key = ds.Key,
                    ValueJson = ds.ValueJson,
                    ValueSizeBytes = ds.ValueSizeBytes,
                    CreatedAt = DateTime.UtcNow.AddDays(-14)
                };
                await context.PluginDataStores.AddAsync(dataStore, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 7. Plugin Webhook Subscriptions ──
        var webhooks = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0006-plug-0000-000000000001"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = "match.finished",
                CallbackUrl = "https://match-analyzer.scripe.io/webhooks/matches",
                IsActive = true
            },
            new
            {
                Id = Guid.Parse("33333333-0006-plug-0000-000000000001"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                EventType = "session.tactics_saved",
                CallbackUrl = "https://tactics-board-ai.scripe.io/api/webhooks/tactics",
                IsActive = true
            }
        };

        foreach (var wh in webhooks)
        {
            var existing = await context.PluginWebhookSubscriptions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == wh.Id, ct);
            if (existing == null)
            {
                var sub = new PluginWebhookSubscription
                {
                    Id = wh.Id,
                    PluginInstallationId = wh.PluginInstallationId,
                    TenantId = wh.TenantId,
                    EventType = wh.EventType,
                    CallbackUrl = wh.CallbackUrl,
                    IsActive = wh.IsActive,
                    CreatedAt = DateTime.UtcNow.AddDays(-14)
                };
                await context.PluginWebhookSubscriptions.AddAsync(sub, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 8. Plugin Execution Logs ──
        var logs = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0007-plug-0000-000000000001"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Endpoint = "/tactics/simulate",
                HttpMethod = "GET",
                HttpStatusCode = (int?)200,
                DurationMs = 85,
                IsSuccess = true,
                ErrorMessage = (string?)null,
                ExecutedAt = DateTime.UtcNow.AddHours(-3)
            },
            new
            {
                Id = Guid.Parse("11111111-0007-plug-0000-000000000002"),
                PluginInstallationId = ahlyInstId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Endpoint = "/heatmaps/generate",
                HttpMethod = "POST",
                HttpStatusCode = (int?)200,
                DurationMs = 142,
                IsSuccess = true,
                ErrorMessage = (string?)null,
                ExecutedAt = DateTime.UtcNow.AddHours(-1)
            },
            new
            {
                Id = Guid.Parse("33333333-0007-plug-0000-000000000001"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                Endpoint = "/pitch/3d-render",
                HttpMethod = "POST",
                HttpStatusCode = (int?)200,
                DurationMs = 210,
                IsSuccess = true,
                ErrorMessage = (string?)null,
                ExecutedAt = DateTime.UtcNow.AddHours(-4)
            },
            new
            {
                Id = Guid.Parse("33333333-0007-plug-0000-000000000002"),
                PluginInstallationId = falconInstId,
                TenantId = DevSeedConstants.FalconTenantId,
                Endpoint = "/tactics/export-pdf",
                HttpMethod = "POST",
                HttpStatusCode = (int?)200,
                DurationMs = 95,
                IsSuccess = true,
                ErrorMessage = (string?)null,
                ExecutedAt = DateTime.UtcNow.AddMinutes(-40)
            }
        };

        foreach (var l in logs)
        {
            var existing = await context.PluginExecutionLogs.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == l.Id, ct);
            if (existing == null)
            {
                var execLog = new PluginExecutionLog
                {
                    Id = l.Id,
                    PluginInstallationId = l.PluginInstallationId,
                    TenantId = l.TenantId,
                    Endpoint = l.Endpoint,
                    HttpMethod = l.HttpMethod,
                    HttpStatusCode = l.HttpStatusCode,
                    DurationMs = l.DurationMs,
                    IsSuccess = l.IsSuccess,
                    ErrorMessage = l.ErrorMessage,
                    ExecutedAt = l.ExecutedAt,
                    CreatedAt = l.ExecutedAt
                };
                await context.PluginExecutionLogs.AddAsync(execLog, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Plugins dev data seeding complete ✅");
    }
}
