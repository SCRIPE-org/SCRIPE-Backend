using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Startup service that discovers and seeds module feature definitions.
/// Modules register their features via <see cref="IModuleFeatureProvider"/>.
/// </summary>
public class ModuleFeatureRegistryService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly ILogger<ModuleFeatureRegistryService> _logger;

    public ModuleFeatureRegistryService(
        IServiceScopeFactory scopeFactory,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        ILogger<ModuleFeatureRegistryService> logger)
    {
        _scopeFactory = scopeFactory;
        _featureProviders = featureProviders;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting module feature registry seeding...");

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        var allDefinitions = _featureProviders
            .SelectMany(p => p.GetFeatureDefinitions())
            .ToList();

        var existingKeys = await db.ModuleFeatureDefinitions
            .Select(f => f.Key)
            .ToListAsync(cancellationToken);

        var newDefinitions = allDefinitions
            .Where(d => !existingKeys.Contains(d.Key))
            .ToList();

        if (newDefinitions.Count > 0)
        {
            foreach (var def in newDefinitions)
            {
                db.ModuleFeatureDefinitions.Add(new ModuleFeatureDefinition
                {
                    Id = Guid.NewGuid(),
                    Key = def.Key,
                    Module = def.ModuleName,
                    DisplayNameEn = def.DisplayNameEn,
                    DisplayNameAr = def.DisplayNameAr ?? string.Empty,
                    Type = def.ValueType,
                    DefaultValue = def.DefaultValue,
                    DescriptionEn = def.Description,
                    IsEnforceable = def.IsEnforceable,
                    SortOrder = def.SortOrder,
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Seeded {Count} new module feature definitions", newDefinitions.Count);
        }
        else
        {
            _logger.LogInformation("All module feature definitions are up to date");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Interface for modules to register their feature definitions.
/// Each module implements this to declare available features.
/// </summary>
public interface IModuleFeatureProvider
{
    IEnumerable<ModuleFeatureDefinitionSeed> GetFeatureDefinitions();
}

/// <summary>Seed data for a module feature definition.</summary>
public record ModuleFeatureDefinitionSeed(
    string Key,
    string ModuleName,
    string DisplayNameEn,
    string? DisplayNameAr,
    FeatureValueType ValueType,
    string DefaultValue,
    string? Description,
    bool IsEnforceable = true,
    string? Category = null,
    int SortOrder = 0);

/// <summary>
/// Built-in Entitlements module feature provider.
/// Registers core billing features.
/// </summary>
public class EntitlementsModuleFeatureProvider : IModuleFeatureProvider
{
    public IEnumerable<ModuleFeatureDefinitionSeed> GetFeatureDefinitions()
    {
        yield return new("Entitlements.MaxPlansPerTenant", "Entitlements",
            "Max Plans Per Tenant", "الحد الأقصى للخطط لكل مستأجر",
            FeatureValueType.Numeric, "10", "Maximum number of plans a tenant can create");

        yield return new("Entitlements.MaxUsersPerPlan", "Entitlements",
            "Max Users Per Plan", "الحد الأقصى للمستخدمين لكل خطة",
            FeatureValueType.Numeric, "100", "Maximum users that can subscribe to a single plan");

        yield return new("Entitlements.StripeConnectEnabled", "Entitlements",
            "Stripe Connect", "ربط سترايب",
            FeatureValueType.Boolean, "false", "Enable Stripe Connect for tenant monetization");

        yield return new("Entitlements.InvoiceGenerationEnabled", "Entitlements",
            "Invoice Generation", "إنشاء الفواتير",
            FeatureValueType.Boolean, "true", "Enable automatic invoice generation");

        yield return new("Entitlements.CustomBrandingEnabled", "Entitlements",
            "Custom Invoice Branding", "العلامة التجارية المخصصة للفواتير",
            FeatureValueType.Boolean, "false", "Allow tenants to customize invoice branding");

        yield return new("Entitlements.UsageMeteringEnabled", "Entitlements",
            "Usage Metering", "قياس الاستخدام",
            FeatureValueType.Boolean, "false", "Enable usage-based metering and billing");

        yield return new("Entitlements.DunningEnabled", "Entitlements",
            "Dunning Engine", "محرك التحصيل",
            FeatureValueType.Boolean, "true", "Enable automatic dunning for failed payments");

        yield return new("Entitlements.RevenueAnalyticsEnabled", "Entitlements",
            "Revenue Analytics", "تحليلات الإيرادات",
            FeatureValueType.Boolean, "true", "Enable revenue analytics dashboard");
    }
}
