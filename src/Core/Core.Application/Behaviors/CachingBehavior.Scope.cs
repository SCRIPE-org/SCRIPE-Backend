using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Behaviors;

public sealed partial class CachingBehavior<TRequest, TResponse>
{
    private bool TryResolveDirectHandler(out Type handlerInterfaceType, out object directHandler)
    {
        if (
            _serviceProvider is not null
            && typeof(IRequest<TResponse>).IsAssignableFrom(typeof(TRequest))
        )
        {
            handlerInterfaceType = typeof(IRequestHandler<,>).MakeGenericType(
                typeof(TRequest),
                typeof(TResponse)
            );
            var resolved = _serviceProvider.GetService(handlerInterfaceType);
            if (resolved is not null)
            {
                directHandler = resolved;
                return true;
            }
        }

        handlerInterfaceType = null!;
        directHandler = null!;
        return false;
    }

    private static async Task<TResponse> InvokeDirectHandlerAsync(
        Type handlerInterfaceType,
        object directHandler,
        TRequest request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var handleMethod =
                handlerInterfaceType.GetMethod("Handle")
                ?? throw new InvalidOperationException(
                    $"Could not locate Handle method on '{handlerInterfaceType.FullName}'."
                );
            var taskObj = handleMethod.Invoke(directHandler, [request, cancellationToken]);
            return taskObj is Task<TResponse> typedTask
                ? await typedTask
                : throw new InvalidOperationException(
                    $"Handler '{handlerInterfaceType.FullName}' did not return Task<{typeof(TResponse).Name}>."
                );
        }
        catch (TargetInvocationException tie) when (tie.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
            throw;
        }
    }

    private INavigationCacheStampService ResolveNavStampService() =>
        _serviceProvider?.GetService<INavigationCacheStampService>()
        ?? new NavigationCacheStampService(_cache);

    private IOperationalScopeCacheStampService ResolveOperationalScopeStampService() =>
        _serviceProvider?.GetService<IOperationalScopeCacheStampService>()
        ?? new OperationalScopeCacheStampService(_cache);

    private async Task<string> BuildScopedCacheKeyAsync(
        string cacheKey,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(cacheKey))
        {
            throw new InvalidOperationException(
                $"Cache key for '{typeof(TRequest).FullName}' cannot be empty."
            );
        }

        var tenantScope = _currentUser.EffectiveTenantId?.ToString("N") ?? "platform";
        var userScope = _currentUser.Id?.ToString("N") ?? "anonymous";
        var actorScope =
            _currentUser.IsSystemProtectedUser ? "system-protected"
            : _currentUser.IsSuperUser ? "super-user"
            : _currentUser.IsOperationalUser ? "user"
            : "user";
        var hierarchyScope = _currentUser.IncludeChildTenants ? "hierarchy" : "own";
        var membershipScope = _currentUser.IsMembershipContext ? "1" : "0";
        var impScope = _currentUser.IsImpersonating
            ? (_currentUser.ImpersonatorUserId?.ToString("N") ?? "1")
            : "0";
        var mcpScope =
            _currentUser.MustChangePassword
            || string.Equals(
                _currentUser.GetClaim("mcp"),
                "true",
                StringComparison.OrdinalIgnoreCase
            )
                ? "1"
                : "0";
        var patScope = ResolvePatScope();

        var scopedCacheKey = TenantCacheScope.BuildScopedPrefix(
            _currentUser.EffectiveTenantId,
            cacheKey
        );

        var scoped =
            $"{scopedCacheKey}::scope:t={tenantScope};u={userScope};a={actorScope};h={hierarchyScope};m={membershipScope};imp={impScope};mcp={mcpScope};pat={patScope}";

        if (cacheKey.StartsWith(AuthorizedNavigationPrefix, StringComparison.Ordinal))
        {
            var navStamp = await ResolveNavStampService()
                .GetStampTokenAsync(
                    _currentUser.Id,
                    _currentUser.EffectiveTenantId,
                    cancellationToken
                );
            scoped = $"{scoped};navv={navStamp}";
        }

        var opScopeStamp = await ResolveOperationalScopeStampService()
            .GetStampAsync(_currentUser.Id, _currentUser.EffectiveTenantId, cancellationToken);
        var authzScope = ResolveSecurityContextScope();

        return $"{scoped};opv={opScopeStamp};perm={authzScope}";
    }

    private string ResolvePatScope()
    {
        var isPat =
            _currentUser.IsPersonalAccessToken
            || string.Equals(
                _currentUser.GetClaim("auth_method"),
                "pat",
                StringComparison.OrdinalIgnoreCase
            );
        if (!isPat)
            return "0";

        if (!string.IsNullOrWhiteSpace(_currentUser.PatScopeKey))
            return _currentUser.PatScopeKey!;

        var ordered = _currentUser
            .Permissions.Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

        if (ordered.Length == 0)
            return "empty";

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', ordered)));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}
