using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Behaviors;

public sealed partial class CachingBehavior<TRequest, TResponse>
{
    private async Task InvalidateExactKeyAcrossHierarchyAsync(
        Guid effectiveTenantId,
        string key,
        CancellationToken cancellationToken
    )
    {
        var isGlobalKey = TenantCacheScope.IsGlobalCatalogPrefix(key);
        var parentScopedKeyPrefix = isGlobalKey
            ? key
            : TenantCacheScope.BuildScopedPrefix(effectiveTenantId, key);

        await _cache.RemoveByPrefixAsync(
            $"{parentScopedKeyPrefix}::scope:t={effectiveTenantId:N};",
            cancellationToken
        );

        if (_serviceProvider?.GetService<ITenantHierarchyService>() is { } hierarchyService)
        {
            var descendantIds = await hierarchyService.GetDescendantIdsAsync(
                effectiveTenantId,
                cancellationToken
            );
            foreach (var childId in descendantIds)
            {
                if (childId == Guid.Empty)
                    continue;

                var childScopedKeyPrefix = isGlobalKey
                    ? key
                    : TenantCacheScope.BuildScopedPrefix(childId, key);
                await _cache.RemoveByPrefixAsync(
                    $"{childScopedKeyPrefix}::scope:t={childId:N};",
                    cancellationToken
                );
            }
        }
    }

    private async Task InvalidateTenantScopedPrefixAsync(
        string prefix,
        CancellationToken cancellationToken
    )
    {
        if (
            _currentUser.IncludeChildTenants
            && _currentUser.EffectiveTenantId is Guid effectiveTenantId
            && effectiveTenantId != Guid.Empty
            && !TenantCacheScope.IsGlobalCatalogPrefix(prefix)
        )
        {
            await InvalidatePrefixAcrossHierarchyAsync(
                effectiveTenantId,
                prefix,
                cancellationToken
            );
            return;
        }

        if (
            _currentUser.EffectiveTenantId is Guid scopedTenantId
            && scopedTenantId != Guid.Empty
            && !TenantCacheScope.IsGlobalCatalogPrefix(prefix)
        )
        {
            await CacheGenerationFence.BumpGenerationForPrefixAsync(
                _cache,
                scopedTenantId,
                prefix,
                cancellationToken
            );
        }

        var effectivePrefix = TenantCacheScope.BuildScopedPrefix(
            _currentUser.EffectiveTenantId,
            prefix
        );
        await _cache.RemoveByPrefixAsync(effectivePrefix, cancellationToken);
    }

    private async Task InvalidatePrefixAcrossHierarchyAsync(
        Guid effectiveTenantId,
        string prefix,
        CancellationToken cancellationToken
    )
    {
        await CacheGenerationFence.BumpGenerationForPrefixAsync(
            _cache,
            effectiveTenantId,
            prefix,
            cancellationToken
        );
        await _cache.RemoveByPrefixAsync(
            TenantCacheScope.BuildScopedPrefix(effectiveTenantId, prefix),
            cancellationToken
        );

        if (_serviceProvider?.GetService<ITenantHierarchyService>() is { } hierarchyService)
        {
            var descendantIds = await hierarchyService.GetDescendantIdsAsync(
                effectiveTenantId,
                cancellationToken
            );
            foreach (var childId in descendantIds)
            {
                if (childId == Guid.Empty)
                    continue;

                await CacheGenerationFence.BumpGenerationForPrefixAsync(
                    _cache,
                    childId,
                    prefix,
                    cancellationToken
                );
                await _cache.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(childId, prefix),
                    cancellationToken
                );
            }
        }
    }

    private async Task BumpNavigationStampForInvalidatorAsync(
        IInvalidatesCache invalidator,
        CancellationToken cancellationToken
    )
    {
        var stampService = ResolveNavStampService();
        if (
            _currentUser.EffectiveTenantId is Guid effectiveTenantId
            && effectiveTenantId != Guid.Empty
            && !IsGlobalNavigationInvalidator(invalidator)
        )
        {
            await stampService.BumpTenantAsync(effectiveTenantId, cancellationToken);
            if (
                _currentUser.IncludeChildTenants
                || ShouldBumpDescendantNavigationStamps(invalidator)
            )
            {
                await BumpDescendantNavigationStampsAsync(
                    stampService,
                    effectiveTenantId,
                    cancellationToken
                );
            }

            return;
        }

        await stampService.BumpGlobalAsync(cancellationToken);
    }

    private static bool ShouldBumpDescendantNavigationStamps(IInvalidatesCache invalidator)
    {
        foreach (var prefix in invalidator.CachePrefixesToInvalidate)
        {
            if (
                prefix.StartsWith("Roles:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Permissions:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Admin:", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGlobalNavigationInvalidator(IInvalidatesCache invalidator)
    {
        foreach (var prefix in invalidator.CachePrefixesToInvalidate)
        {
            if (
                prefix.StartsWith("Workspaces:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("MenuItems:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Editions:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("EditionVersions:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Features:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("UserGroup:", StringComparison.OrdinalIgnoreCase)
                || prefix.StartsWith("Subscriptions:", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    private async Task BumpDescendantNavigationStampsAsync(
        INavigationCacheStampService stampService,
        Guid effectiveTenantId,
        CancellationToken cancellationToken
    )
    {
        if (_serviceProvider?.GetService<ITenantHierarchyService>() is not { } hierarchyService)
            return;

        var descendantIds = await hierarchyService.GetDescendantIdsAsync(
            effectiveTenantId,
            cancellationToken
        );
        foreach (var childId in descendantIds)
        {
            if (childId != Guid.Empty)
            {
                await stampService.BumpTenantAsync(childId, cancellationToken);
            }
        }
    }

    private string ResolveSecurityContextScope()
    {
        if (!_currentUser.IsAuthenticated)
            return "0";

        var builder = new StringBuilder();

        if (_currentUser.Roles is { } rawRoles)
        {
            var roles = rawRoles
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(r => r, StringComparer.Ordinal);
            foreach (var role in roles)
            {
                builder.Append("r:").Append(role).Append('\n');
            }
        }

        if (_currentUser.Permissions is { } rawPermissions)
        {
            var permissions = rawPermissions
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim().ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(p => p, StringComparer.Ordinal);
            foreach (var permission in permissions)
            {
                builder.Append("p:").Append(permission).Append('\n');
            }
        }

        if (_currentUser.PermissionScopes is { Count: > 0 } scopes)
        {
            foreach (var entry in scopes.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                builder
                    .Append("s:")
                    .Append(entry.Key.Trim().ToLowerInvariant())
                    .Append('=')
                    .Append(entry.Value.Trim().ToLowerInvariant())
                    .Append('\n');
            }
        }

        if (_currentUser.RestrictedFields is { Count: > 0 } restricted)
        {
            foreach (
                var entry in restricted.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            )
            {
                builder.Append("f:").Append(entry.Key.Trim().ToLowerInvariant()).Append(':');
                if (entry.Value is { Count: > 0 } fields)
                {
                    var sortedFields = fields
                        .Where(f => !string.IsNullOrWhiteSpace(f))
                        .Select(f => f.Trim().ToLowerInvariant())
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(f => f, StringComparer.Ordinal);
                    builder.Append(string.Join(',', sortedFields));
                }

                builder.Append('\n');
            }
        }

        if (builder.Length == 0)
            return "0";

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}
