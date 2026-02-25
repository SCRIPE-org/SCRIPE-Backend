using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Bundle catalog on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
///
/// Bundles are named packages that map to sets of permission grants/denies
/// and feature toggles. They are expanded during tenant provisioning.
/// </summary>
public static class BundleSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("BundleSeeder");

        var bundles = GetBundleDefinitions();
        var created = 0;

        foreach (var def in bundles)
        {
            var existing = await dbContext
                .Bundles.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Name == def.Name);
            if (existing != null)
                continue;

            var bundle = new Bundle
            {
                Id = Guid.NewGuid(),
                Name = def.Name,
                DisplayNameEn = def.DisplayNameEn,
                DisplayNameAr = def.DisplayNameAr,
                Description = def.Description,
                Scope = "system",
                CreatedByTenantId = null,
                IsSystem = true,
                IsActive = true,
            };

            // Add permission rules
            foreach (var (code, mode) in def.PermissionRules)
            {
                bundle.PermissionRules.Add(
                    new BundlePermissionRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        PermissionCode = code,
                        Mode = mode,
                        IsActive = true,
                    }
                );
            }

            // Add feature rules
            foreach (var (featureName, value) in def.FeatureRules)
            {
                bundle.FeatureRules.Add(
                    new BundleFeatureRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundle.Id,
                        FeatureName = featureName,
                        Value = value,
                        IsActive = true,
                    }
                );
            }

            await dbContext.Bundles.AddAsync(bundle);
            created++;
        }

        if (created > 0)
        {
            await dbContext.SaveChangesAsync();
            logger.LogInformation("BundleSeeder: Created {Count} new bundle(s)", created);
        }
        else
        {
            logger.LogDebug("BundleSeeder: All bundles already exist, nothing to create");
        }
    }

    // ── Bundle Definitions ──────────────────────────────────

    private static List<BundleDef> GetBundleDefinitions() =>
        [
            // ── Packages.AdminBasic ──
            // All standard admin permissions EXCEPT impersonation and bulk operations
            new(
                "Packages.AdminBasic",
                "Basic Admin Access",
                "وصول المشرف الأساسي",
                "Standard admin permissions without impersonation or bulk operations",
                PermissionRules:
                [
                    ("admins.view", "grant"),
                    ("admins.view_details", "grant"),
                    ("admins.create", "grant"),
                    ("admins.update", "grant"),
                    ("admins.delete", "grant"),
                    ("admins.assign_roles", "grant"),
                    ("admins.reset_password", "grant"),
                    ("admins.impersonate", "deny"),
                    ("admins.bulk_activate", "deny"),
                    ("admins.bulk_deactivate", "deny"),
                    ("admins.bulk_delete", "deny"),
                    ("admins.transfer", "deny"),
                ],
                FeatureRules:
                [
                    ("Identity.Impersonation.Enabled", "false"),
                    ("Identity.BulkOperations.Enabled", "false"),
                ]
            ),
            // ── Packages.AdminFull ──
            // All admin permissions including impersonation and bulk operations
            new(
                "Packages.AdminFull",
                "Full Admin Access",
                "وصول المشرف الكامل",
                "Full admin permissions including impersonation and bulk operations",
                PermissionRules: [("admins.*", "grant")],
                FeatureRules:
                [
                    ("Identity.Impersonation.Enabled", "true"),
                    ("Identity.BulkOperations.Enabled", "true"),
                    ("Identity.DrillDown.Enabled", "true"),
                ]
            ),
            // ── Packages.TenantManagement ──
            // Tenant management permissions (view, create, drill-down)
            new(
                "Packages.TenantManagement",
                "Tenant Management",
                "إدارة المستأجرين",
                "Tenant management with drill-down capability",
                PermissionRules: [("tenants.*", "grant"), ("tenants.cascade_delete", "deny")],
                FeatureRules:
                [
                    ("Identity.DrillDown.Enabled", "true"),
                    ("Identity.CascadeDelete.Enabled", "false"),
                ]
            ),
        ];

    private sealed record BundleDef(
        string Name,
        string DisplayNameEn,
        string DisplayNameAr,
        string Description,
        List<(string Code, string Mode)> PermissionRules,
        List<(string FeatureName, string Value)> FeatureRules
    );
}
