using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds default editions (Free, Standard) on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
/// Editions are only created if no editions exist yet.
/// </summary>
public static class EditionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("EditionSeeder");

        // Only seed if no editions exist
        var (existing, count) = await editionRepo.GetPagedAsync(1, 1, null, true);
        if (count > 0)
        {
            logger.LogInformation("EditionSeeder: Editions already exist, skipping");
            return;
        }

        // Load all features for reference
        var allFeatures = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // Seed Free edition
        var freeEdition = CreateEdition(
            "Free",
            "Free",
            "مجاني",
            "Basic free plan with limited features.",
            GetFreeFeatureValues(featureByName)
        );

        // Seed Standard edition
        var standardEdition = CreateEdition(
            "Standard",
            "Standard",
            "قياسي",
            "Standard plan with generous feature limits.",
            GetStandardFeatureValues(featureByName)
        );

        await editionRepo.AddAsync(freeEdition);
        await editionRepo.AddAsync(standardEdition);
        await unitOfWork.SaveChangesAsync();

        // ── Attach Bundles to Standard Edition ──
        var dbContext = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var bundlesToAttach = new[] { "Packages.AdminFull", "Packages.TenantManagement" };
        var bundles = await dbContext
            .Bundles.Where(b => bundlesToAttach.Contains(b.Name) && !b.IsDeleted)
            .ToListAsync();

        foreach (var bundle in bundles)
        {
            await dbContext.EditionBundles.AddAsync(
                new EditionBundle
                {
                    Id = Guid.NewGuid(),
                    EditionId = standardEdition.Id,
                    BundleId = bundle.Id,
                    IsActive = true,
                }
            );
        }

        if (bundles.Count > 0)
            await dbContext.SaveChangesAsync();

        logger.LogInformation(
            "EditionSeeder: Created 2 default editions (Free: {FreeFeatures} features, Standard: {StandardFeatures} features, {BundleCount} bundles attached to Standard)",
            freeEdition.Features.Count,
            standardEdition.Features.Count,
            bundles.Count
        );
    }

    private static Edition CreateEdition(
        string name,
        string displayNameEn,
        string displayNameAr,
        string description,
        List<EditionFeature> features
    )
    {
        var editionId = Guid.NewGuid();

        // Set EditionId on all features
        foreach (var f in features)
            f.EditionId = editionId;

        return new Edition
        {
            Id = editionId,
            Name = name,
            DisplayNameEn = displayNameEn,
            DisplayNameAr = displayNameAr,
            Description = description,
            IsSystem = true,
            IsRetired = false,
            IsActive = true,
            Features = features,
        };
    }

    private static List<EditionFeature> GetFreeFeatureValues(Dictionary<string, Feature> features)
    {
        var values = new Dictionary<string, string>
        {
            ["Identity.Enabled"] = "true",
            ["Identity.MaxAdminsPerTenant"] = "5",
            ["Identity.MaxRolesPerTenant"] = "3",
            ["Identity.MaxDirectChildren"] = "0",
            ["Identity.Require2FA"] = "false",
            ["Identity.AuditRetentionDays"] = "30",
            ["Identity.UserGroups"] = "false",
            // Granular Identity features (disabled on Free)
            ["Identity.Impersonation.Enabled"] = "false",
            ["Identity.DrillDown.Enabled"] = "false",
            ["Identity.BulkOperations.Enabled"] = "false",
            ["Identity.CascadeDelete.Enabled"] = "false",
            ["Communication.Enabled"] = "true",
            ["Communication.EmailTemplates"] = "false",
            ["Communication.Webhooks"] = "false",
            ["Media.Enabled"] = "true",
            ["Media.MaxStorageMB"] = "256",
            ["Tenancy.MaxDepth"] = "1",
            ["Tenancy.RetailerEditions"] = "false",
        };

        return BuildFeatures(features, values);
    }

    private static List<EditionFeature> GetStandardFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = new Dictionary<string, string>
        {
            ["Identity.Enabled"] = "true",
            ["Identity.MaxAdminsPerTenant"] = "50",
            ["Identity.MaxRolesPerTenant"] = "10",
            ["Identity.MaxDirectChildren"] = "5",
            ["Identity.Require2FA"] = "false",
            ["Identity.AuditRetentionDays"] = "90",
            ["Identity.UserGroups"] = "true",
            // Granular Identity features (enabled on Standard)
            ["Identity.Impersonation.Enabled"] = "true",
            ["Identity.DrillDown.Enabled"] = "true",
            ["Identity.BulkOperations.Enabled"] = "true",
            ["Identity.CascadeDelete.Enabled"] = "false",
            ["Communication.Enabled"] = "true",
            ["Communication.EmailTemplates"] = "true",
            ["Communication.Webhooks"] = "true",
            ["Media.Enabled"] = "true",
            ["Media.MaxStorageMB"] = "5120",
            ["Tenancy.MaxDepth"] = "3",
            ["Tenancy.RetailerEditions"] = "false",
        };

        return BuildFeatures(features, values);
    }

    /// <summary>
    /// Build EditionFeature records for ALL features in the catalog.
    /// Features explicitly listed in <paramref name="overrides"/> get the specified value.
    /// All other features get the "disabled" default (false / 0 / "").
    /// This ensures every edition starts with every feature explicitly set — nothing is left undefined.
    /// </summary>
    private static List<EditionFeature> BuildFeatures(
        Dictionary<string, Feature> features,
        Dictionary<string, string> overrides
    )
    {
        var result = new List<EditionFeature>();

        foreach (var (name, feature) in features)
        {
            // Use the explicit override if provided, otherwise disabled default
            var value = overrides.TryGetValue(name, out var overrideValue)
                ? overrideValue
                : GetDisabledDefault(feature.ValueType);

            result.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    FeatureId = feature.Id,
                    Value = value,
                    IsActive = true,
                }
            );
        }

        return result;
    }

    /// <summary>
    /// Returns the "disabled" default for each value type:
    /// Boolean → "false", Numeric → "0", String → ""
    /// </summary>
    private static string GetDisabledDefault(FeatureValueType type) =>
        type switch
        {
            FeatureValueType.Boolean => "false",
            FeatureValueType.Numeric => "0",
            _ => "",
        };
}
