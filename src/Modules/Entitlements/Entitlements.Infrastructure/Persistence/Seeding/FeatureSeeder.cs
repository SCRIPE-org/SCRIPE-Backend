using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the initial Feature catalog on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
///
/// Features are defined by the platform and represent controllable
/// capabilities/quotas that editions can configure.
/// </summary>
public static class FeatureSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("FeatureSeeder");
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

        var features = GetFeatureDefinitions();
        var created = 0;

        foreach (var def in features)
        {
            var existing = await repo.GetByNameAsync(def.Name);
            if (existing != null)
                continue;

            await repo.AddAsync(
                new Feature
                {
                    Id = Guid.NewGuid(),
                    Name = def.Name,
                    ValueType = def.ValueType,
                    DefaultValue = def.DefaultValue,
                    Module = def.Module,
                    Description = def.Description,
                    IsSystem = true,
                    IsActive = true,
                }
            );

            created++;
        }

        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("FeatureSeeder: Created {Count} new features", created);
        }
    }

    private static List<FeatureDef> GetFeatureDefinitions() =>
        [
            // ── Identity Module ──
            F(
                "Identity.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Identity module access"
            ),
            F(
                "Identity.MaxAdminsPerTenant",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum admins per tenant (-1 = unlimited)"
            ),
            F(
                "Identity.MaxRolesPerTenant",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum roles per tenant (-1 = unlimited)"
            ),
            F(
                "Identity.MaxDirectChildren",
                FeatureValueType.Numeric,
                "-1",
                "Identity",
                "Maximum direct child tenants (-1 = unlimited)"
            ),
            F(
                "Identity.Require2FA",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Force two-factor authentication"
            ),
            F(
                "Identity.AuditRetentionDays",
                FeatureValueType.Numeric,
                "90",
                "Identity",
                "Days to retain audit logs"
            ),
            F(
                "Identity.UserGroups",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "User groups feature"
            ),
            // ── Identity Granular Toggles (Dual-gate: typically set via Bundles) ──
            F(
                "Identity.Impersonation.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Admin impersonation capability"
            ),
            F(
                "Identity.DrillDown.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Tenant drill-down capability"
            ),
            F(
                "Identity.BulkOperations.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Identity",
                "Bulk admin operations (activate/deactivate/delete)"
            ),
            F(
                "Identity.CascadeDelete.Enabled",
                FeatureValueType.Boolean,
                "false",
                "Identity",
                "Cascade tenant deletion"
            ),
            // ── Communication Module ──
            F(
                "Communication.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Communication module access"
            ),
            F(
                "Communication.EmailTemplates",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Custom email templates"
            ),
            F(
                "Communication.Webhooks",
                FeatureValueType.Boolean,
                "true",
                "Communication",
                "Webhook subscriptions"
            ),
            // ── Media Module ──
            F(
                "Media.Enabled",
                FeatureValueType.Boolean,
                "true",
                "Media",
                "Media/file upload module access"
            ),
            F(
                "Media.MaxStorageMB",
                FeatureValueType.Numeric,
                "1024",
                "Media",
                "Maximum storage per tenant in MB (-1 = unlimited)"
            ),
            // ── Tenancy Module ──
            F(
                "Tenancy.MaxDepth",
                FeatureValueType.Numeric,
                "3",
                "Tenancy",
                "Maximum tenant hierarchy depth"
            ),
            F(
                "Tenancy.RetailerEditions",
                FeatureValueType.Boolean,
                "false",
                "Tenancy",
                "Allow tenant to create retail editions"
            ),
        ];

    private static FeatureDef F(
        string name,
        FeatureValueType type,
        string defaultVal,
        string module,
        string desc
    ) => new(name, type, defaultVal, module, desc);

    private sealed record FeatureDef(
        string Name,
        FeatureValueType ValueType,
        string DefaultValue,
        string Module,
        string Description
    );
}
