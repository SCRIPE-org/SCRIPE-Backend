using System.Globalization;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

public sealed partial class FeatureChecker : ILocalTenantCredentialLimitSource
{
    /// <inheritdoc />
    public async Task<int?> GetCredentialLimitAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty)
            return null;

        ct.ThrowIfCancellationRequested();
        var version = _cache.CaptureVersion(tenantId);
        try
        {
            // The general feature cache is already merged and loses the source of -1.
            // Credential limits need the raw values and a check for in-flight invalidation.
            using var scope = _serviceProvider.CreateScope();
            var services = scope.ServiceProvider;
            var elevation = services.GetService<IRlsElevationScope>();
            using var readScope = elevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "FeatureChecker.GetCredentialLimitAsync"
            );
            var limit = await ReadCredentialLimitAsync(services, tenantId, ct);
            ct.ThrowIfCancellationRequested();
            return version == _cache.CaptureVersion(tenantId) ? limit : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            _logger.LogWarning("Unable to verify the tenant credential limit.");
            return null;
        }
    }

    private static async Task<int?> ReadCredentialLimitAsync(
        IServiceProvider services,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var feature = await services.GetRequiredService<IFeatureRepository>()
            .GetByNameAsync(ITenantCredentialLimitSource.FeatureName, ct);
        if (
            feature is not
            {
                IsActive: true,
                IsDeleted: false,
                IsMarketingOnly: false,
                ValueType: FeatureValueType.Numeric,
            }
        )
            return null;

        var custom = await services.GetRequiredService<IFeatureOverrideRepository>()
            .GetByTenantAndFeatureAsync(tenantId, feature.Id, includeDeleted: false, ct);
        if (custom is not null)
        {
            return custom.TenantId == tenantId && custom.FeatureId == feature.Id && !custom.IsDeleted
                ? ParseCredentialLimit(custom.Value)
                : null;
        }

        var subscriptions = await services.GetRequiredService<ISubscriptionRepository>()
            .GetActiveForTenantAsync(tenantId, ct);
        int? merged = null;
        var now = DateTime.UtcNow;
        foreach (var subscription in subscriptions)
        {
            if (subscription.TenantId != tenantId || subscription.IsDeleted)
                return null;

            foreach (var item in subscription.Edition.Features)
            {
                if (item.IsDeleted || item.FeatureId != feature.Id)
                    continue;

                if (
                    subscription.Edition.IsDeleted
                    || subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Trialing)
                    || subscription.StartDate > now
                    || subscription.EndDate <= now
                    || (
                        subscription.Status == SubscriptionStatus.Trialing
                        && (subscription.TrialEndsAt ?? subscription.EndDate) is null
                    )
                    || (subscription.Status == SubscriptionStatus.Trialing && subscription.TrialEndsAt <= now)
                    || ParseCredentialLimit(item.Value) is not int value
                )
                    return null;

                // Validate every contributor even after an unlimited edition wins.
                merged = merged == -1 || value == -1 ? -1 : Math.Max(merged ?? 0, value);
            }
        }

        if (merged.HasValue)
            return merged;
        var fallback = ParseCredentialLimit(feature.DefaultValue);
        return fallback is >= 0 ? fallback : null;
    }

    private static int? ParseCredentialLimit(string? value)
    {
        if (value == "-1")
            return -1;
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }
}
