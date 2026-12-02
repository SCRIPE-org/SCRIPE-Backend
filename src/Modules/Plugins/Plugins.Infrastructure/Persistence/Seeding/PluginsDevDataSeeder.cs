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
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("PluginsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsDbContext>();

        // ── 1. Plugin Definitions ──
        var pluginDefs = new[]
        {
            new
            {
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
                IconUrl = (string?)"https://cdn.scripe.io/plugins/match-analyzer/icon.png",
            },
            new
            {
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
                IconUrl = (string?)"https://cdn.scripe.io/plugins/tactics-board/icon.png",
            },
        };

        foreach (var pd in pluginDefs)
        {
            var existing = await context
                .PluginDefinitions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.Key == pd.Key, ct);
            if (existing == null)
            {
                var def = new PluginDefinition
                {
                    Id = Guid.NewGuid(),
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
                    CreatedAt = DateTime.UtcNow.AddDays(-60),
                };
                await context.PluginDefinitions.AddAsync(def, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var matchAnalyzerDef = await context
            .PluginDefinitions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Key == "scripe.match-analyzer", ct);
        var tacticsBoardDef = await context
            .PluginDefinitions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Key == "scripe.tactics-board-pro", ct);

        // ── 2. Plugin Versions ──
        if (matchAnalyzerDef != null && tacticsBoardDef != null)
        {
            var versions = new[]
            {
                new
                {
                    PluginDefinitionId = matchAnalyzerDef.Id,
                    Version = "1.0.0",
                    ReleaseNotes = "Initial stable release of match heatmap analyzer",
                    ReleaseNotesAr = "الإصدار الثابت الأول لمحلل الخريطة الحرارية للمباريات",
                    ManifestJson = "{\"id\":\"scripe.match-analyzer\",\"version\":\"1.0.0\",\"tier\":\"Tier1\"}",
                    IsLatest = true,
                    ReleasedAt = DateTime.UtcNow.AddDays(-45),
                },
                new
                {
                    PluginDefinitionId = tacticsBoardDef.Id,
                    Version = "1.0.0",
                    ReleaseNotes = "Initial launch of 3D set-piece tactics board",
                    ReleaseNotesAr = "الإطلاق الأولي للوحة تكتيكات الكرات الثابتة ثلاثية الأبعاد",
                    ManifestJson = "{\"id\":\"scripe.tactics-board-pro\",\"version\":\"1.0.0\",\"tier\":\"Tier2\"}",
                    IsLatest = true,
                    ReleasedAt = DateTime.UtcNow.AddDays(-50),
                },
            };

            foreach (var pv in versions)
            {
                var existing = await context
                    .PluginVersions.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.PluginDefinitionId == pv.PluginDefinitionId
                            && x.Version == pv.Version,
                        ct
                    );
                if (existing == null)
                {
                    var ver = new PluginVersion
                    {
                        Id = Guid.NewGuid(),
                        PluginDefinitionId = pv.PluginDefinitionId,
                        Version = pv.Version,
                        ReleaseNotes = pv.ReleaseNotes,
                        ReleaseNotesAr = pv.ReleaseNotesAr,
                        ManifestJson = pv.ManifestJson,
                        IsLatest = pv.IsLatest,
                        ReleasedAt = pv.ReleasedAt,
                        CreatedAt = pv.ReleasedAt,
                    };
                    await context.PluginVersions.AddAsync(ver, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            var matchAnalyzerVer = await context
                .PluginVersions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x => x.PluginDefinitionId == matchAnalyzerDef.Id && x.Version == "1.0.0",
                    ct
                );
            var tacticsBoardVer = await context
                .PluginVersions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x => x.PluginDefinitionId == tacticsBoardDef.Id && x.Version == "1.0.0",
                    ct
                );

            // ── 3. Plugin Installations ──
            if (matchAnalyzerVer != null && tacticsBoardVer != null)
            {
                var installations = new[]
                {
                    new
                    {
                        PluginDefinitionId = matchAnalyzerDef.Id,
                        PluginVersionId = matchAnalyzerVer.Id,
                        TenantId = DevSeedConstants.AhlyTenantId,
                        Status = InstallationStatus.Active,
                        InstalledAt = DateTime.UtcNow.AddDays(-20),
                        InstalledByUserId = DevSeedConstants.AhlySuperAdminId,
                        HealthCheckPassing = true,
                        LastHealthCheckAt = (DateTime?)DateTime.UtcNow.AddHours(-1),
                        SettingsJson = "{\"trackingFrequency\":\"10Hz\",\"pitchOverlay\":\"NaturalTurf\"}",
                    },
                    new
                    {
                        PluginDefinitionId = tacticsBoardDef.Id,
                        PluginVersionId = tacticsBoardVer.Id,
                        TenantId = DevSeedConstants.FalconTenantId,
                        Status = InstallationStatus.Active,
                        InstalledAt = DateTime.UtcNow.AddDays(-15),
                        InstalledByUserId = DevSeedConstants.FalconSuperAdminId,
                        HealthCheckPassing = true,
                        LastHealthCheckAt = (DateTime?)DateTime.UtcNow.AddHours(-2),
                        SettingsJson = "{\"courtView\":\"Panoramic\",\"exportFormat\":\"PDF\"}",
                    },
                    new
                    {
                        PluginDefinitionId = matchAnalyzerDef.Id,
                        PluginVersionId = matchAnalyzerVer.Id,
                        TenantId = DevSeedConstants.ArabContractorsTenantId,
                        Status = InstallationStatus.Active,
                        InstalledAt = DateTime.UtcNow.AddDays(-10),
                        InstalledByUserId = DevSeedConstants.ArabContractorsSuperAdminId,
                        HealthCheckPassing = true,
                        LastHealthCheckAt = (DateTime?)DateTime.UtcNow.AddHours(-1),
                        SettingsJson = "{\"trackingFrequency\":\"10Hz\",\"pitchOverlay\":\"OthmanStadium\"}",
                    },
                };

                foreach (var pi in installations)
                {
                    var existing = await context
                        .PluginInstallations.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(
                            x =>
                                x.PluginDefinitionId == pi.PluginDefinitionId
                                && x.TenantId == pi.TenantId,
                            ct
                        );
                    if (existing == null)
                    {
                        var inst = new PluginInstallation
                        {
                            Id = Guid.NewGuid(),
                            PluginDefinitionId = pi.PluginDefinitionId,
                            PluginVersionId = pi.PluginVersionId,
                            TenantId = pi.TenantId,
                            Status = pi.Status,
                            InstalledAt = pi.InstalledAt,
                            InstalledByUserId = pi.InstalledByUserId,
                            HealthCheckPassing = pi.HealthCheckPassing,
                            LastHealthCheckAt = pi.LastHealthCheckAt,
                            SettingsJson = pi.SettingsJson,
                            CreatedAt = pi.InstalledAt,
                        };
                        await context.PluginInstallations.AddAsync(inst, ct);
                        await context.SaveChangesAsync(ct);
                    }
                }

                var ahlyInst = await context
                    .PluginInstallations.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.PluginDefinitionId == matchAnalyzerDef.Id
                            && x.TenantId == DevSeedConstants.AhlyTenantId,
                        ct
                    );
                var falconInst = await context
                    .PluginInstallations.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.PluginDefinitionId == tacticsBoardDef.Id
                            && x.TenantId == DevSeedConstants.FalconTenantId,
                        ct
                    );

                if (ahlyInst != null && falconInst != null)
                {
                    // ── 4. Plugin Permission Grants ──
                    var grants = new[]
                    {
                        new
                        {
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            Permission = "tactics.read",
                            GrantedByUserId = DevSeedConstants.AhlySuperAdminId,
                        },
                        new
                        {
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            Permission = "venue.read",
                            GrantedByUserId = DevSeedConstants.AhlySuperAdminId,
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            Permission = "tactics.manage",
                            GrantedByUserId = DevSeedConstants.FalconSuperAdminId,
                        },
                    };

                    foreach (var g in grants)
                    {
                        var existing = await context
                            .PluginPermissionGrants.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(
                                x =>
                                    x.PluginInstallationId == g.PluginInstallationId
                                    && x.Permission == g.Permission,
                                ct
                            );
                        if (existing == null)
                        {
                            var grant = new PluginPermissionGrant
                            {
                                Id = Guid.NewGuid(),
                                PluginInstallationId = g.PluginInstallationId,
                                TenantId = g.TenantId,
                                Permission = g.Permission,
                                GrantedByUserId = g.GrantedByUserId,
                                CreatedAt = DateTime.UtcNow.AddDays(-15),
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
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            KeyPrefix = "pk_live_ahly",
                            KeyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                            IsActive = true,
                            ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1),
                            LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-30),
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            KeyPrefix = "pk_live_falcon",
                            KeyHash = "ca978112ca1bbdcafac231b39a23dc4da786eff8147c4e72b9807785afee48bb",
                            IsActive = true,
                            ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1),
                            LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-12),
                        },
                    };

                    foreach (var k in apiKeys)
                    {
                        var existing = await context
                            .PluginApiKeys.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(
                                x =>
                                    x.PluginInstallationId == k.PluginInstallationId
                                    && x.KeyPrefix == k.KeyPrefix,
                                ct
                            );
                        if (existing == null)
                        {
                            var apiKey = new PluginApiKey
                            {
                                Id = Guid.NewGuid(),
                                PluginInstallationId = k.PluginInstallationId,
                                TenantId = k.TenantId,
                                KeyPrefix = k.KeyPrefix,
                                KeyHash = k.KeyHash,
                                IsActive = k.IsActive,
                                ExpiresAt = k.ExpiresAt,
                                LastUsedAt = k.LastUsedAt,
                                CreatedAt = DateTime.UtcNow.AddDays(-15),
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
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            Namespace = "analytics.config",
                            Key = "heatmap_palette",
                            ValueJson = "{\"palette\":\"turbo\",\"blurRadius\":15,\"intensity\":0.85,\"resolution\":\"high\"}",
                            ValueSizeBytes = 82L,
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            Namespace = "tactics.drawings",
                            Key = "default_preset",
                            ValueJson = "{\"formation\":\"4-3-3\",\"lineThickness\":2,\"arrowStyle\":\"curved\",\"colorScheme\":\"contrast\"}",
                            ValueSizeBytes = 94L,
                        },
                    };

                    foreach (var ds in dataStores)
                    {
                        var existing = await context
                            .PluginDataStores.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(
                                x =>
                                    x.PluginInstallationId == ds.PluginInstallationId
                                    && x.Namespace == ds.Namespace
                                    && x.Key == ds.Key,
                                ct
                            );
                        if (existing == null)
                        {
                            var dataStore = new PluginDataStore
                            {
                                Id = Guid.NewGuid(),
                                PluginInstallationId = ds.PluginInstallationId,
                                TenantId = ds.TenantId,
                                Namespace = ds.Namespace,
                                Key = ds.Key,
                                ValueJson = ds.ValueJson,
                                ValueSizeBytes = ds.ValueSizeBytes,
                                CreatedAt = DateTime.UtcNow.AddDays(-14),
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
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            EventType = "match.finished",
                            CallbackUrl = "https://match-analyzer.scripe.io/webhooks/matches",
                            IsActive = true,
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            EventType = "session.tactics_saved",
                            CallbackUrl = "https://tactics-board-ai.scripe.io/api/webhooks/tactics",
                            IsActive = true,
                        },
                    };

                    foreach (var wh in webhooks)
                    {
                        var existing = await context
                            .PluginWebhookSubscriptions.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(
                                x =>
                                    x.PluginInstallationId == wh.PluginInstallationId
                                    && x.EventType == wh.EventType,
                                ct
                            );
                        if (existing == null)
                        {
                            var sub = new PluginWebhookSubscription
                            {
                                Id = Guid.NewGuid(),
                                PluginInstallationId = wh.PluginInstallationId,
                                TenantId = wh.TenantId,
                                EventType = wh.EventType,
                                CallbackUrl = wh.CallbackUrl,
                                IsActive = wh.IsActive,
                                CreatedAt = DateTime.UtcNow.AddDays(-14),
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
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            Endpoint = "/tactics/simulate",
                            HttpMethod = "GET",
                            HttpStatusCode = (int?)200,
                            DurationMs = 85,
                            IsSuccess = true,
                            ErrorMessage = (string?)null,
                            ExecutedAt = DateTime.UtcNow.AddHours(-3),
                        },
                        new
                        {
                            PluginInstallationId = ahlyInst.Id,
                            TenantId = DevSeedConstants.AhlyTenantId,
                            Endpoint = "/heatmaps/generate",
                            HttpMethod = "POST",
                            HttpStatusCode = (int?)200,
                            DurationMs = 142,
                            IsSuccess = true,
                            ErrorMessage = (string?)null,
                            ExecutedAt = DateTime.UtcNow.AddHours(-1),
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            Endpoint = "/pitch/3d-render",
                            HttpMethod = "POST",
                            HttpStatusCode = (int?)200,
                            DurationMs = 210,
                            IsSuccess = true,
                            ErrorMessage = (string?)null,
                            ExecutedAt = DateTime.UtcNow.AddHours(-4),
                        },
                        new
                        {
                            PluginInstallationId = falconInst.Id,
                            TenantId = DevSeedConstants.FalconTenantId,
                            Endpoint = "/tactics/export-pdf",
                            HttpMethod = "POST",
                            HttpStatusCode = (int?)200,
                            DurationMs = 95,
                            IsSuccess = true,
                            ErrorMessage = (string?)null,
                            ExecutedAt = DateTime.UtcNow.AddMinutes(-40),
                        },
                    };

                    foreach (var l in logs)
                    {
                        var existing = await context
                            .PluginExecutionLogs.IgnoreQueryFilters()
                            .FirstOrDefaultAsync(
                                x =>
                                    x.PluginInstallationId == l.PluginInstallationId
                                    && x.Endpoint == l.Endpoint
                                    && x.ExecutedAt == l.ExecutedAt,
                                ct
                            );
                        if (existing == null)
                        {
                            var execLog = new PluginExecutionLog
                            {
                                Id = Guid.NewGuid(),
                                PluginInstallationId = l.PluginInstallationId,
                                TenantId = l.TenantId,
                                Endpoint = l.Endpoint,
                                HttpMethod = l.HttpMethod,
                                HttpStatusCode = l.HttpStatusCode,
                                DurationMs = l.DurationMs,
                                IsSuccess = l.IsSuccess,
                                ErrorMessage = l.ErrorMessage,
                                ExecutedAt = l.ExecutedAt,
                                CreatedAt = l.ExecutedAt,
                            };
                            await context.PluginExecutionLogs.AddAsync(execLog, ct);
                            await context.SaveChangesAsync(ct);
                        }
                    }
                }
            }
        }

        logger.LogInformation("Plugins dev data seeding complete ✅");
    }
}
