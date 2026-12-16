using System.Collections.Concurrent;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Core.Application.Tests.Caching;

/// <summary>
/// Negative cross-tenant and authorization-scope isolation tests for
/// <see cref="CachingBehavior{TRequest,TResponse}"/> covering hierarchy invalidation
/// (<c>IncludeChildTenants</c>), narrowed navigation stamp bumps, and role/FLS/scope key isolation.
/// </summary>
public sealed class TenantHierarchyCacheIsolationTests
{
    private sealed record SampleTenantEntityQuery(string Key) : IRequest<Result<string>>, ICacheable
    {
        public string CacheKey => Key;
        public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
    }

    private sealed record SampleNavQuery : IRequest<Result<string>>, ICacheable
    {
        public string CacheKey => "AuthorizedNavigation:__isolation__";
        public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
    }

    private sealed record SamplePrefixMutatingCommand(params string[] Prefixes)
        : IRequest<Result>,
            IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => Prefixes;
    }

    private sealed record SampleExactKeyMutatingCommand(params string[] Keys)
        : IRequest<Result>,
            IInvalidatesCache
    {
        public string[] CacheKeysToInvalidate => Keys;
        public string[] CachePrefixesToInvalidate => [];
    }

    [Fact]
    public async Task IncludeChildTenants_PrefixInvalidation_EvictsParentAndDescendantsOnly_NeverUnrelatedTenantsOrBarePrefix()
    {
        var cache = new RecordingScopedCacheService();
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var unrelatedTenant = Guid.NewGuid();
        var readerId = Guid.NewGuid();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .GetDescendantIdsAsync(parentTenant, Arg.Any<CancellationToken>())
            .Returns([childTenant]);

        var sp = new ServiceCollection().AddSingleton(hierarchy).BuildServiceProvider();

        // Populate cached reads across parent, descendant, and unrelated tenant B
        await SeedQueryAsync(cache, sp, parentTenant, readerId, "Facilities:1", "parent-fac");
        await SeedQueryAsync(cache, sp, childTenant, readerId, "Facilities:2", "child-fac");
        await SeedQueryAsync(cache, sp, unrelatedTenant, readerId, "Facilities:3", "unrelated-fac");
        await cache.SetAsync("Facilities:legacy-unprefixed", "must-stay-untouched");

        var hierarchyWriter = CreateTenantUser(parentTenant, Guid.NewGuid(), includeChildren: true);
        var cmdBehavior = new CachingBehavior<SamplePrefixMutatingCommand, Result>(
            cache,
            hierarchyWriter,
            NullLogger<CachingBehavior<SamplePrefixMutatingCommand, Result>>.Instance,
            sp
        );

        var res = await cmdBehavior.Handle(
            new SamplePrefixMutatingCommand("Facilities:"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        cache.RemovedPrefixes.Should().NotContain("Facilities:");
        cache
            .RemovedPrefixes.Should()
            .Equal([$"t={parentTenant:N}:Facilities:", $"t={childTenant:N}:Facilities:"]);

        cache.Keys.Should().NotContain(k => k.StartsWith($"t={parentTenant:N}:Facilities:"));
        cache.Keys.Should().NotContain(k => k.StartsWith($"t={childTenant:N}:Facilities:"));
        cache
            .Keys.Should()
            .Contain(k => k.StartsWith($"t={unrelatedTenant:N}:Facilities:3::scope:"));
        cache.Keys.Should().Contain("Facilities:legacy-unprefixed");
    }

    [Fact]
    public async Task IncludeChildTenants_ExactKeyInvalidation_EvictsParentAndDescendantsOnly_NeverUnrelatedTenantsOrGlobalKey()
    {
        var cache = new RecordingScopedCacheService();
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var unrelatedTenant = Guid.NewGuid();
        var sharedFeatureKey = "Features:shared-item";
        var entityKey = "StaffMembers:record-99";
        var readerId = Guid.NewGuid();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .GetDescendantIdsAsync(parentTenant, Arg.Any<CancellationToken>())
            .Returns([childTenant]);
        var sp = new ServiceCollection().AddSingleton(hierarchy).BuildServiceProvider();

        await SeedQueryAsync(cache, sp, parentTenant, readerId, entityKey, "p-staff");
        await SeedQueryAsync(cache, sp, childTenant, readerId, entityKey, "c-staff");
        await SeedQueryAsync(cache, sp, unrelatedTenant, readerId, entityKey, "u-staff");

        await SeedQueryAsync(cache, sp, parentTenant, readerId, sharedFeatureKey, "p-feat");
        await SeedQueryAsync(cache, sp, childTenant, readerId, sharedFeatureKey, "c-feat");
        await SeedQueryAsync(cache, sp, unrelatedTenant, readerId, sharedFeatureKey, "u-feat");

        var hierarchyWriter = CreateTenantUser(parentTenant, Guid.NewGuid(), includeChildren: true);
        var cmdBehavior = new CachingBehavior<SampleExactKeyMutatingCommand, Result>(
            cache,
            hierarchyWriter,
            NullLogger<CachingBehavior<SampleExactKeyMutatingCommand, Result>>.Instance,
            sp
        );

        await cmdBehavior.Handle(
            new SampleExactKeyMutatingCommand(entityKey, sharedFeatureKey),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        cache.RemovedPrefixes.Should().NotContain($"{entityKey}::scope:");
        cache.RemovedPrefixes.Should().NotContain($"{sharedFeatureKey}::scope:");

        cache.Keys.Should().NotContain(k => k.StartsWith($"t={parentTenant:N}:{entityKey}"));
        cache.Keys.Should().NotContain(k => k.StartsWith($"t={childTenant:N}:{entityKey}"));
        cache
            .Keys.Should()
            .Contain(k => k.StartsWith($"t={unrelatedTenant:N}:{entityKey}::scope:"));

        cache.Keys.Should().NotContain(k => k.Contains($"t={parentTenant:N};"));
        cache.Keys.Should().NotContain(k => k.Contains($"t={childTenant:N};"));
        cache
            .Keys.Should()
            .Contain(k => k.StartsWith($"{sharedFeatureKey}::scope:t={unrelatedTenant:N};"));
    }

    [Fact]
    public async Task PlatformAdmin_ExactKeyInvalidation_TargetsPlatformScopeOnly_NotTenantEntries()
    {
        var cache = new RecordingScopedCacheService();
        var tenantA = Guid.NewGuid();
        var sp = new ServiceCollection().BuildServiceProvider();

        await SeedQueryAsync(cache, sp, null, Guid.NewGuid(), "Branches:item-1", "platform-val");
        await SeedQueryAsync(cache, sp, tenantA, Guid.NewGuid(), "Branches:item-1", "tenant-val");

        var platformWriter = CreateTenantUser(null, Guid.NewGuid(), includeChildren: false);
        var cmdBehavior = new CachingBehavior<SampleExactKeyMutatingCommand, Result>(
            cache,
            platformWriter,
            NullLogger<CachingBehavior<SampleExactKeyMutatingCommand, Result>>.Instance,
            sp
        );

        await cmdBehavior.Handle(
            new SampleExactKeyMutatingCommand("Branches:item-1"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        cache.RemovedPrefixes.Should().Contain("Branches:item-1::scope:t=platform;");
        cache.RemovedPrefixes.Should().NotContain("Branches:item-1::scope:");
        cache.Keys.Should().Contain(k => k.StartsWith($"t={tenantA:N}:Branches:item-1::scope:"));
    }

    [Fact]
    public async Task IncludeChildTenants_AndAdminOrTenantPrefixedNavigationInvalidators_BumpScopedTenantStamps_NeverGlobalStamp()
    {
        var cache = new RecordingScopedCacheService();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .GetDescendantIdsAsync(parentTenant, Arg.Any<CancellationToken>())
            .Returns([childTenant]);
        var sp = new ServiceCollection()
            .AddSingleton(navStamp)
            .AddSingleton(hierarchy)
            .BuildServiceProvider();

        var hierarchyAdmin = CreateTenantUser(parentTenant, Guid.NewGuid(), includeChildren: true);
        var behavior = new CachingBehavior<SamplePrefixMutatingCommand, Result>(
            cache,
            hierarchyAdmin,
            NullLogger<CachingBehavior<SamplePrefixMutatingCommand, Result>>.Instance,
            sp
        );

        await behavior.Handle(
            new SamplePrefixMutatingCommand(
                "Admin:",
                "Roles:",
                "Permissions:",
                "AuthorizedNavigation:"
            ),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        await behavior.Handle(
            new SamplePrefixMutatingCommand("Tenant:", "Permissions:", "AuthorizedNavigation:"),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        await navStamp.Received(2).BumpTenantAsync(parentTenant, Arg.Any<CancellationToken>());
        await navStamp.Received(2).BumpTenantAsync(childTenant, Arg.Any<CancellationToken>());
        await navStamp.DidNotReceive().BumpGlobalAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RoleOrAdminInheritanceInvalidator_WithoutHierarchyHeader_BumpsDescendantNavStamps_NeverUnrelatedTenantsOrGlobal()
    {
        var cache = new RecordingScopedCacheService();
        var stampService = new NavigationCacheStampService(cache);
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var unrelatedTenant = Guid.NewGuid();
        var readerId = Guid.NewGuid();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .GetDescendantIdsAsync(parentTenant, Arg.Any<CancellationToken>())
            .Returns([childTenant]);
        var sp = new ServiceCollection()
            .AddSingleton<INavigationCacheStampService>(stampService)
            .AddSingleton(hierarchy)
            .BuildServiceProvider();

        var childReader = CreateTenantUser(childTenant, readerId, includeChildren: false);
        var childNavBehavior = new CachingBehavior<SampleNavQuery, Result<string>>(
            cache,
            childReader,
            NullLogger<CachingBehavior<SampleNavQuery, Result<string>>>.Instance,
            sp
        );
        var unrelatedReader = CreateTenantUser(unrelatedTenant, readerId, includeChildren: false);
        var unrelatedNavBehavior = new CachingBehavior<SampleNavQuery, Result<string>>(
            cache,
            unrelatedReader,
            NullLogger<CachingBehavior<SampleNavQuery, Result<string>>>.Instance,
            sp
        );

        var childReads = 0;
        var unrelatedReads = 0;
        (
            await childNavBehavior.Handle(
                new SampleNavQuery(),
                () => Task.FromResult(Result.Success($"child-{++childReads}")),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be("child-1");
        (
            await unrelatedNavBehavior.Handle(
                new SampleNavQuery(),
                () => Task.FromResult(Result.Success($"unrelated-{++unrelatedReads}")),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be("unrelated-1");

        // Parent writer omits X-Tenant-Scope: Hierarchy (includeChildren: false) when mutating Admin:/Roles:/Permissions:
        var parentWriter = CreateTenantUser(parentTenant, Guid.NewGuid(), includeChildren: false);
        var mutationBehavior = new CachingBehavior<SamplePrefixMutatingCommand, Result>(
            cache,
            parentWriter,
            NullLogger<CachingBehavior<SamplePrefixMutatingCommand, Result>>.Instance,
            sp
        );

        var mutationRes = await mutationBehavior.Handle(
            new SamplePrefixMutatingCommand(
                "Admin:",
                "Roles:",
                "Permissions:",
                "AuthorizedNavigation:"
            ),
            () => Task.FromResult(Result.Success()),
            CancellationToken.None
        );
        mutationRes.IsSuccess.Should().BeTrue();

        (await cache.GetLongAsync(NavigationCacheStampService.TenantKey(parentTenant)))
            .Should()
            .BeGreaterThan(0);
        (await cache.GetLongAsync(NavigationCacheStampService.TenantKey(childTenant)))
            .Should()
            .BeGreaterThan(0);
        (await cache.GetLongAsync(NavigationCacheStampService.TenantKey(unrelatedTenant)))
            .Should()
            .BeNull();
        (await cache.GetLongAsync("nav:v:g")).Should().BeNull();

        (
            await childNavBehavior.Handle(
                new SampleNavQuery(),
                () => Task.FromResult(Result.Success($"child-{++childReads}")),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be("child-2");
        (
            await unrelatedNavBehavior.Handle(
                new SampleNavQuery(),
                () => Task.FromResult(Result.Success($"unrelated-{++unrelatedReads}")),
                CancellationToken.None
            )
        )
            .Value.Should()
            .Be("unrelated-1");
    }

    [Fact]
    public async Task BuildScopedCacheKey_DifferentiatesRolesPermissionsPermissionScopesAndRestrictedFields()
    {
        var cache = new RecordingScopedCacheService();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var currentUser = CreateTenantUser(tenantId, adminId, includeChildren: false);

        var behavior = new CachingBehavior<SampleNavQuery, Result<string>>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<SampleNavQuery, Result<string>>>.Instance
        );

        // 1. Baseline authenticated user
        currentUser.Roles.Returns(["HR_MANAGER"]);
        currentUser.Permissions.Returns(["staff-members.view", "staff-members.update"]);
        currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["staff-members.view"] = "hierarchy",
            }
        );
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        await behavior.Handle(
            new SampleNavQuery(),
            () => Task.FromResult(Result.Success("v1")),
            CancellationToken.None
        );

        // 2. FLS restriction added (salary hidden) -> distinct ;perm= key, must miss old entry
        currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["staff-members"] = ["salary"],
            }
        );
        await behavior.Handle(
            new SampleNavQuery(),
            () => Task.FromResult(Result.Success("v2")),
            CancellationToken.None
        );

        // 3. Permission scope narrowed (hierarchy -> own) -> distinct ;perm= key
        currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["staff-members.view"] = "own",
            }
        );
        await behavior.Handle(
            new SampleNavQuery(),
            () => Task.FromResult(Result.Success("v3")),
            CancellationToken.None
        );

        // 4. Role downgraded + permission removed -> distinct ;perm= key
        currentUser.Roles.Returns(["HR_VIEWER"]);
        currentUser.Permissions.Returns(["staff-members.view"]);
        await behavior.Handle(
            new SampleNavQuery(),
            () => Task.FromResult(Result.Success("v4")),
            CancellationToken.None
        );

        cache.SetKeys.Should().HaveCount(4);
        cache.SetKeys.Distinct().Should().HaveCount(4);
        cache
            .SetKeys.Should()
            .OnlyContain(k => k.Contains(";imp=0;mcp=0;pat=0;navv=") && k.Contains(";opv=0;perm="));
    }

    private static ICurrentUser CreateTenantUser(
        Guid? effectiveTenantId,
        Guid adminId,
        bool includeChildren
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(adminId);
        user.EffectiveTenantId.Returns(effectiveTenantId);
        user.TenantId.Returns(effectiveTenantId);
        user.IncludeChildTenants.Returns(includeChildren);
        user.IsAdmin.Returns(true);
        user.Roles.Returns(Array.Empty<string>());
        user.Permissions.Returns(Array.Empty<string>());
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        user.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        return user;
    }

    private static Task<Result<string>> SeedQueryAsync(
        RecordingScopedCacheService cache,
        IServiceProvider sp,
        Guid? tenantId,
        Guid userId,
        string key,
        string value
    )
    {
        var reader = CreateTenantUser(tenantId, userId, includeChildren: false);
        var behavior = new CachingBehavior<SampleTenantEntityQuery, Result<string>>(
            cache,
            reader,
            NullLogger<CachingBehavior<SampleTenantEntityQuery, Result<string>>>.Instance,
            sp
        );
        return behavior.Handle(
            new SampleTenantEntityQuery(key),
            () => Task.FromResult(Result.Success(value)),
            CancellationToken.None
        );
    }

    private sealed class RecordingScopedCacheService : ICacheService
    {
        private readonly ConcurrentDictionary<string, object> _store = new();
        private readonly ConcurrentDictionary<string, long> _longs = new();

        public ICollection<string> Keys => _store.Keys;
        public List<string> SetKeys { get; } = [];
        public List<string> RemovedPrefixes { get; } = [];

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class =>
            Task.FromResult(_store.TryGetValue(key, out var val) ? val as T : null);

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            _store[key] = value;
            SetKeys.Add(key);
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => Task.FromResult(_store.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) =>
            Task.FromResult(
                _longs.AddOrUpdate(key, value, (_, existing) => Math.Max(existing, value))
            );

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_longs.TryGetValue(key, out var v) ? (long?)v : null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            RemovedPrefixes.Add(prefix);
            foreach (
                var k in _store
                    .Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .ToList()
            )
            {
                _store.TryRemove(k, out _);
            }

            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (_store.TryGetValue(key, out var existing) && existing is T typed)
                return typed;
            var created = await factory();
            _store[key] = created;
            return created;
        }
    }
}
