using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent startup seeder that binds the protected internal <c>SCRIPE</c> tenant
/// to the <c>scripe-internal</c> edition via a zero-cost <see cref="SubscriptionType.Lifetime"/>
/// subscription, synchronizes <see cref="QuotaCounter"/> limits, and invalidates feature cache.
/// </summary>
public static class ScripeInternalSubscriptionSeeder
{
    /// <summary>
    /// Ensures the internal <c>SCRIPE</c> tenant holds exactly one active <c>Lifetime</c>
    /// subscription on <c>scripe-internal</c>, provisions quota counters, and invalidates feature cache.
    /// </summary>
    /// <param name="serviceProvider">Root service provider used to create a seeding scope.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        CancellationToken ct = default
    )
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var logger =
            scope
                .ServiceProvider.GetService<ILoggerFactory>()
                ?.CreateLogger("ScripeInternalSubscriptionSeeder")
            ?? NullLogger.Instance;

        var internalEdition = await db
            .Editions.AsNoTracking()
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .FirstOrDefaultAsync(
                e =>
                    e.Name == InternalTenantConstants.ScripeInternalEditionName
                    && e.Scope == EditionScope.Internal
                    && !e.IsDeleted,
                ct
            );

        if (internalEdition is null)
        {
            logger.LogWarning(
                "ScripeInternalSubscriptionSeeder: '{EditionName}' internal edition was not found; skipping subscription provisioning.",
                InternalTenantConstants.ScripeInternalEditionName
            );
            return;
        }

        var tenantResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
        if (tenantResolver is not null)
        {
            var scripeTenant = await tenantResolver.GetByIdAsync(
                InternalTenantConstants.ScripeTenantId,
                ct
            );
            if (scripeTenant is null)
            {
                logger.LogInformation(
                    "ScripeInternalSubscriptionSeeder: SCRIPE internal tenant ({TenantId}) is not present yet; skipping subscription provisioning.",
                    InternalTenantConstants.ScripeTenantId
                );
                return;
            }
        }

        var existingSubs = (
            await db
                .TenantSubscriptions.IgnoreQueryFilters()
                .Where(s =>
                    s.TenantId == InternalTenantConstants.ScripeTenantId
                    && !s.IsDeleted
                    && s.Type != SubscriptionType.AddOn
                )
                .ToListAsync(ct)
        )
            .OrderByDescending(s => s.EditionId == internalEdition.Id)
            .ThenByDescending(s => s.Status == SubscriptionStatus.Active)
            .ThenByDescending(s => s.Type == SubscriptionType.Lifetime)
            .ThenByDescending(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .ToList();

        var hasChanges = false;
        if (existingSubs.Count == 0)
        {
            var now = DateTime.UtcNow;
            var subscription = new TenantSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = InternalTenantConstants.ScripeTenantId,
                EditionId = internalEdition.Id,
                Type = SubscriptionType.Lifetime,
                Status = SubscriptionStatus.Active,
                IsActive = true,
                StartDate = now,
                EndDate = null,
                TrialEndsAt = null,
                GracePeriodEndsAt = null,
                ExpiryBehavior = ExpiryBehavior.Fallback,
                Currency = Currency.EGP,
                BaseAmount = 0m,
                AdjustmentAmount = 0m,
                TotalAmount = 0m,
                TotalAmountUsd = 0m,
                ExchangeRateToUsd = 1.0m,
                PaymentGateway = PaymentGatewayType.Manual,
                CreatedAt = now,
            };

            await db.TenantSubscriptions.AddAsync(subscription, ct);
            hasChanges = true;
            logger.LogInformation(
                "ScripeInternalSubscriptionSeeder: Created Lifetime Active EGP subscription for SCRIPE internal tenant ({TenantId}) on edition '{EditionName}'.",
                InternalTenantConstants.ScripeTenantId,
                internalEdition.Name
            );
        }
        else
        {
            var primary = existingSubs[0];
            if (
                primary.EditionId != internalEdition.Id
                || primary.Type != SubscriptionType.Lifetime
                || primary.Status != SubscriptionStatus.Active
                || !primary.IsActive
                || primary.EndDate != null
                || primary.ExpiryBehavior != ExpiryBehavior.Fallback
                || primary.Currency != Currency.EGP
                || primary.BaseAmount != 0m
                || primary.TotalAmount != 0m
                || primary.TotalAmountUsd != 0m
                || primary.PaymentGateway != PaymentGatewayType.Manual
            )
            {
                primary.EditionId = internalEdition.Id;
                primary.Type = SubscriptionType.Lifetime;
                primary.Status = SubscriptionStatus.Active;
                primary.IsActive = true;
                primary.EndDate = null;
                primary.TrialEndsAt = null;
                primary.GracePeriodEndsAt = null;
                primary.ExpiryBehavior = ExpiryBehavior.Fallback;
                primary.Currency = Currency.EGP;
                primary.BaseAmount = 0m;
                primary.AdjustmentAmount = 0m;
                primary.TotalAmount = 0m;
                primary.TotalAmountUsd = 0m;
                primary.PaymentGateway = PaymentGatewayType.Manual;
                primary.ModifiedAt = DateTime.UtcNow;
                hasChanges = true;

                logger.LogInformation(
                    "ScripeInternalSubscriptionSeeder: Reconciled SCRIPE internal tenant subscription ({SubscriptionId}) to Lifetime Active on '{EditionName}'.",
                    primary.Id,
                    internalEdition.Name
                );
            }

            for (var i = 1; i < existingSubs.Count; i++)
            {
                existingSubs[i].IsDeleted = true;
                existingSubs[i].IsActive = false;
                existingSubs[i].DeletedAt = DateTime.UtcNow;
                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            await db.SaveChangesAsync(ct);
        }

        var quotaProvisioner = scope.ServiceProvider.GetService<IQuotaCounterProvisioner>();
        if (quotaProvisioner is not null)
        {
            var allFeatures = await db
                .Features.IgnoreQueryFilters()
                .Where(f => !f.IsDeleted)
                .AsNoTracking()
                .ToListAsync(ct);

            var featureNamesById = allFeatures
                .Where(f => !string.IsNullOrEmpty(f.Name))
                .ToDictionary(f => f.Id, f => f.Name);

            var overrides = await db
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .Where(o =>
                    o.TenantId == InternalTenantConstants.ScripeTenantId
                    && !o.IsDeleted
                    && o.IsActive
                )
                .Include(o => o.Feature)
                .AsNoTracking()
                .ToListAsync(ct);

            var effectiveFeatures = EffectiveFeatureMapBuilder.Build(
                internalEdition,
                overrides,
                featureNamesById,
                allFeatures: allFeatures
            );

            await quotaProvisioner.ProvisionAsync(
                InternalTenantConstants.ScripeTenantId,
                effectiveFeatures,
                parentTenantId: null,
                ct
            );
        }

        var featureCache = scope.ServiceProvider.GetService<IFeatureCache>();
        featureCache?.InvalidateTenant(InternalTenantConstants.ScripeTenantId);
    }
}
