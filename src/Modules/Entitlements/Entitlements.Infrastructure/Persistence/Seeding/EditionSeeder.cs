using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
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

        logger.LogInformation(
            "EditionSeeder: Created 2 default editions (Free: {FreeFeatures} features, Standard: {StandardFeatures} features)",
            freeEdition.Features.Count,
            standardEdition.Features.Count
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

    private static List<EditionFeature> BuildFeatures(
        Dictionary<string, Feature> features,
        Dictionary<string, string> values
    )
    {
        var result = new List<EditionFeature>();

        foreach (var (name, value) in values)
        {
            if (!features.TryGetValue(name, out var feature))
                continue;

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
}
