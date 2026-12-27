using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Infrastructure.Database;
using Core.Infrastructure.Features;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Identity.Application.Tests.Caching;

/// <summary>
/// Deterministic TOCTOU interleaving and cache-outage resilience tests for custom-domain origin
/// validation, RoleGraph tenant entitlements, tenant-permission cascade retries, and node-level
/// security-policy caching.
/// </summary>
public sealed class CacheFenceConcurrencyAndResilienceTests : IDisposable
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());
    private readonly MemoryCacheService _cacheService;

    public CacheFenceConcurrencyAndResilienceTests()
    {
        _cacheService = new MemoryCacheService(
            _memoryCache,
            NullLogger<MemoryCacheService>.Instance
        );
    }

    public void Dispose() => _memoryCache.Dispose();

    [Fact]
    public async Task AuthOriginAndVerifiedOrigin_InFlightMissDuringDomainRemoval_NeverRestoresRemovedDomainAndPreservesUnrelatedHits()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var removedDomainId = Guid.NewGuid();

        var removedTenant = new Tenant
        {
            Id = tenantId,
            Name = "Removed Domain Club",
            Code = "REMCLUB",
            IsActive = true,
        };
        var removedDomain = new TenantDomain
        {
            Id = removedDomainId,
            TenantId = tenantId,
            Domain = "removed-race.club.org",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = removedTenant,
        };
        var healthyOtherDomain = new TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = otherTenantId,
            Domain = "healthy-other.club.org",
            Type = "custom",
            IsVerified = true,
            IsActive = true,
            IsDeleted = false,
            Tenant = new Tenant
            {
                Id = otherTenantId,
                Name = "Other Healthy Club",
                Code = "OTHERCLUB",
                IsActive = true,
            },
        };

        var inFlightLookupStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseInFlightLookup = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var lookupAttempt = 0;

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .GetActiveVerifiedByDomainAsync("healthy-other.club.org", Arg.Any<CancellationToken>())
            .Returns(healthyOtherDomain);
        domainRepo
            .GetActiveVerifiedByDomainAsync("removed-race.club.org", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var attempt = Interlocked.Increment(ref lookupAttempt);
                if (attempt == 1)
                {
                    inFlightLookupStarted.TrySetResult();
                    return WaitAndReturnAsync(releaseInFlightLookup.Task, removedDomain);
                }

                // Subsequent reads after domain removal commit return null.
                return Task.FromResult<TenantDomain?>(null);
            });
        domainRepo
            .GetByIdAsync(removedDomainId, ct: Arg.Any<CancellationToken>())
            .Returns(removedDomain);

        var hostEnv = Substitute.For<IHostEnvironment>();
        hostEnv.EnvironmentName.Returns(Environments.Production);

        var evaluator = new AuthOriginPolicyEvaluator(
            domainRepo,
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" }),
            hostEnvironment: hostEnv,
            cache: _cacheService
        );
        var originVerifier = new VerifiedOriginEvaluator(
            domainRepo,
            _cacheService,
            MsOptions.Create(
                new CentralFederationOptions
                {
                    Enabled = true,
                    EnableDynamicVerifiedDomainCorsAndCsrf = true,
                }
            ),
            MsOptions.Create(new TenancySettings { PlatformDomain = "admin.scripe.org" }),
            hostEnv
        );

        // Warm unrelated tenant's custom domain cache so we prove per-host eviction preserves hits.
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://healthy-other.club.org",
                otherTenantId,
                "OTHERCLUB",
                isOperationalUser: true
            )
        )
            .Should()
            .BeNull();

        // Start in-flight lookup for removed-race.club.org before domain removal and hold it on SQL.
        var inFlightRefreshCheck = evaluator.ValidateRefreshOriginAsync(
            "https://removed-race.club.org",
            tenantId,
            "REMCLUB",
            isOperationalUser: true
        );
        await inFlightLookupStarted.Task;

        // While lookup 1 is paused holding the healthy snapshot, RemoveTenantDomain commits & evicts.
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("enc-rem-tenant").Returns(tenantId);
        ids.TryDecrypt("enc-rem-domain").Returns(removedDomainId);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var removeHandler = new RemoveTenantDomainCommandHandler(
            domainRepo,
            uow,
            ids,
            localizer,
            verifiedOriginEvaluator: originVerifier
        );
        var removeResult = await removeHandler.Handle(
            new RemoveTenantDomainCommand("enc-rem-tenant", "enc-rem-domain"),
            CancellationToken.None
        );
        removeResult.IsSuccess.Should().BeTrue();

        // Release stale lookup 1 so it reaches its post-read cache publish step AFTER eviction completed.
        releaseInFlightLookup.TrySetResult();
        _ = await inFlightRefreshCheck;

        // Any subsequent refresh or CORS/CSRF origin check MUST reject immediately (never cached for 60s).
        var afterRemovalAuth = await evaluator.ValidateRefreshOriginAsync(
            "https://removed-race.club.org",
            tenantId,
            "REMCLUB",
            isOperationalUser: true
        );
        afterRemovalAuth.Should().NotBeNull();
        afterRemovalAuth!.Code.Should().Be("CROSS_TENANT_ORIGIN_FORBIDDEN");
        (await originVerifier.IsVerifiedOriginAsync("https://removed-race.club.org"))
            .Should()
            .BeFalse();

        // Unrelated healthy domain remained cached (still 1 repository hit total).
        (
            await evaluator.ValidateRefreshOriginAsync(
                "https://healthy-other.club.org",
                otherTenantId,
                "OTHERCLUB",
                isOperationalUser: true
            )
        )
            .Should()
            .BeNull();
        await domainRepo
            .Received(1)
            .GetActiveVerifiedByDomainAsync("healthy-other.club.org", Arg.Any<CancellationToken>());
    }

    private static async Task<TenantDomain?> WaitAndReturnAsync(Task gate, TenantDomain? result)
    {
        await gate;
        return result;
    }

    [Fact]
    public async Task UserRepository_GetWithRolesAsync_ConcurrentEntitlementSync_NeverRestoresStaleEntitlements()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var preAuthUser = Substitute.For<ICurrentUser>();
        preAuthUser.TenantId.Returns((Guid?)null);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (
            var seed = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                preAuthUser
            )
        )
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Club Race",
                    Code = "CLUB_RACE",
                    IsActive = true,
                }
            );
            seed.Permissions.Add(
                new Permission
                {
                    Id = permId,
                    Resource = "crm.leads",
                    Action = "view",
                    RequiredModule = "CRM",
                    IsActive = true,
                }
            );
            seed.TenantPermissions.Add(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permId,
                    IsActive = true,
                }
            );
            seed.Roles.Add(
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    Code = "STAFF",
                    NameEn = "Staff",
                    NameAr = "موظف",
                    Priority = 10,
                    IsActive = true,
                }
            );
            seed.RolePermissions.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = permId,
                    IsActive = true,
                }
            );
            seed.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "race.user",
                    Email = "race.admin@scripe.test",
                    PasswordHash = "hash",
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
            seed.UserRoles.Add(
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    RoleId = roleId,
                }
            );
            await seed.SaveChangesAsync();
        }

        // Pause the first reader right after DB read (pre-SetAsync generation fence read)
        // so TenantPermissionManager commits revocation & bumps generation concurrently.
        var dbSnapshotReadDone = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseReaderToFence = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var genKey = CacheGenerationFence.BuildTenantEntitlementsGenerationKey(tenantId);
        var readerGenReads = 0;

        var pausedReaderCache = new InterceptingCacheService(
            _cacheService,
            onBeforeGetLong: async key =>
            {
                if (
                    string.Equals(key, genKey, StringComparison.Ordinal)
                    && Interlocked.Increment(ref readerGenReads) == 2
                )
                {
                    dbSnapshotReadDone.TrySetResult();
                    await releaseReaderToFence.Task;
                }
            }
        );

        await using var readerCtx = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            preAuthUser
        );
        var racingRepo = new UserRepository(readerCtx, preAuthUser, pausedReaderCache);
        var inFlightLoad = racingRepo.GetWithRolesAsync(userId);
        await dbSnapshotReadDone.Task;

        // Sync removes permId from SQLite and evicts/bumps generation via TenantPermissionManager.
        await using (
            var syncCtx = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                preAuthUser
            )
        )
        {
            var tpRepo = Substitute.For<ITenantPermissionRepository>();
            tpRepo
                .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
                .Returns([permId]);
            tpRepo
                .HardDeletePermissionsFromTenantsAsync(
                    Arg.Any<IEnumerable<Guid>>(),
                    Arg.Any<IEnumerable<Guid>>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async ci =>
                {
                    await syncCtx
                        .TenantPermissions.IgnoreQueryFilters()
                        .Where(tp => tp.TenantId == tenantId && tp.PermissionId == permId)
                        .ExecuteDeleteAsync(ci.ArgAt<CancellationToken>(2));
                    return 1;
                });
            var permRepo = Substitute.For<IPermissionRepository>();
            permRepo.GetAllModuleTaggedIdsAsync(Arg.Any<CancellationToken>()).Returns([permId]);
            var rpRepo = Substitute.For<IRolePermissionRepository>();
            var uow = Substitute.For<Core.Domain.Abstractions.IUnitOfWork>();

            var manager = new TenantPermissionManager(
                tpRepo,
                permRepo,
                rpRepo,
                uow,
                NullLogger<TenantPermissionManager>.Instance,
                cacheService: _cacheService
            );
            await manager.SyncPermissionsForModulesAsync(
                tenantId,
                [],
                new Dictionary<string, string>(),
                Guid.NewGuid()
            );
        }

        // Release stale reader holding old [permId] snapshot; generation mismatch must block caching.
        releaseReaderToFence.TrySetResult();
        _ = await inFlightLoad;

        // Subsequent cold and warm loads MUST see empty TenantPermissions (never stale [permId]).
        await using var verifyCtx = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            preAuthUser
        );
        var freshRepo = new UserRepository(verifyCtx, preAuthUser, _cacheService);
        var firstFresh = await freshRepo.GetWithRolesAsync(userId);
        var secondWarm = await freshRepo.GetWithRolesAsync(userId);

        firstFresh.Should().NotBeNull();
        firstFresh!.Tenant!.TenantPermissions.Should().BeEmpty();
        secondWarm!.Tenant!.TenantPermissions.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateTenantPermissionsCommandHandler_PlatformOperatorRetryAfterParentCacheFailure_EvictsDescendantSubtree()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var grandchildId = Guid.NewGuid();
        var unrelatedId = Guid.NewGuid();
        var removedPermId = Guid.NewGuid();

        foreach (var id in new[] { parentId, childId, grandchildId, unrelatedId })
        {
            await _cacheService.SetAsync(
                UserRepository.BuildTenantEntitlementsCacheKey(id),
                new UserRepository.CachedTenantPermissionList([
                    new UserRepository.CachedTenantPermissionItem(
                        Guid.NewGuid(),
                        id,
                        removedPermId,
                        true,
                        false,
                        "crm",
                        "view",
                        false
                    ),
                ])
            );
        }

        var failParentRemovalOnce = true;
        var transientCache = new InterceptingCacheService(
            _cacheService,
            onBeforeRemoveByPrefix: prefix =>
            {
                if (
                    failParentRemovalOnce
                    && prefix.StartsWith(
                        TenantCacheScope.BuildScopedPrefix(parentId, "Permissions:"),
                        StringComparison.Ordinal
                    )
                )
                {
                    failParentRemovalOnce = false;
                    throw new InvalidOperationException("Simulated transient cache failure");
                }

                return Task.CompletedTask;
            }
        );

        var tenantRepo = Substitute.For<ITenantRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var tpRepo = Substitute.For<ITenantPermissionRepository>();
        var rpRepo = Substitute.For<IRolePermissionRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var scopeSvc = Substitute.For<IDataScopeService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var audit = Substitute.For<IAuditService>();
        var permCache = Substitute.For<IUserPermissionCache>();
        var publisher = Substitute.For<IPublisher>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.Arg<string>());

        ids.TryDecrypt("enc-parent").Returns(parentId);
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(parentId).Returns(true);
        currentUser.TenantId.Returns((Guid?)null);
        tenantRepo
            .GetByIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = parentId,
                    Name = "Parent",
                    Code = "PARENT",
                }
            );
        tenantRepo
            .GetDirectChildIdsAsync(
                Arg.Is<IEnumerable<Guid>>(p => p.Contains(parentId)),
                Arg.Any<CancellationToken>()
            )
            .Returns([childId]);
        tenantRepo
            .GetDirectChildIdsAsync(
                Arg.Is<IEnumerable<Guid>>(p => p.Contains(childId)),
                Arg.Any<CancellationToken>()
            )
            .Returns([grandchildId]);
        tenantRepo
            .GetDirectChildIdsAsync(
                Arg.Is<IEnumerable<Guid>>(p => !p.Contains(parentId) && !p.Contains(childId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        scopeSvc
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var persistedPermissions = new List<TenantPermission>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = parentId,
                PermissionId = removedPermId,
            },
        };
        tpRepo
            .GetByTenantIdAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(_ => persistedPermissions.ToList());
        tpRepo
            .RemoveAllDirectAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var removed = persistedPermissions.Count;
                persistedPermissions.Clear();
                return removed;
            });
        tpRepo
            .FilterTenantIdsHavingAnyPermissionsAsync(
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<List<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.ArgAt<IReadOnlyList<Guid>>(0).ToList());
        permRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                ci.Arg<IEnumerable<Guid>>()
                    .Distinct()
                    .Select(id => new Permission
                    {
                        Id = id,
                        Resource = "crm",
                        Action = "view",
                    })
                    .ToList()
            );
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var handler = new UpdateTenantPermissionsCommandHandler(
            tenantRepo,
            permRepo,
            tpRepo,
            rpRepo,
            ids,
            uow,
            scopeSvc,
            currentUser,
            audit,
            permCache,
            publisher,
            localizer,
            cacheService: transientCache
        );

        // Attempt 1 commits DB removal then throws inside RemoveByPrefixAsync(parentId).
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new UpdateTenantPermissionsCommand("enc-parent", []),
                CancellationToken.None
            )
        );

        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(childId)))
            .Should()
            .BeTrue();
        (
            await _cacheService.ExistsAsync(
                UserRepository.BuildTenantEntitlementsCacheKey(grandchildId)
            )
        )
            .Should()
            .BeTrue();

        // Attempt 2 sees empty removedPermissionIds, yet must still evict parent + full subtree.
        var retry = await handler.Handle(
            new UpdateTenantPermissionsCommand("enc-parent", []),
            CancellationToken.None
        );
        retry.IsSuccess.Should().BeTrue();

        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(parentId)))
            .Should()
            .BeFalse();
        (await _cacheService.ExistsAsync(UserRepository.BuildTenantEntitlementsCacheKey(childId)))
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                UserRepository.BuildTenantEntitlementsCacheKey(grandchildId)
            )
        )
            .Should()
            .BeFalse();
        (
            await _cacheService.ExistsAsync(
                UserRepository.BuildTenantEntitlementsCacheKey(unrelatedId)
            )
        )
            .Should()
            .BeTrue();
    }

    private sealed class InterceptingCacheService(
        ICacheService inner,
        Func<string, Task>? onBeforeGet = null,
        Func<string, Task>? onBeforeSet = null,
        Func<string, Task>? onBeforeGetLong = null,
        Func<string, Task>? onBeforeRemoveByPrefix = null
    ) : ICacheService
    {
        public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class
        {
            if (onBeforeGet is not null)
                await onBeforeGet(key);
            return await inner.GetAsync<T>(key, ct);
        }

        public async Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (onBeforeSet is not null)
                await onBeforeSet(key);
            await inner.SetAsync(key, value, expiration, ct);
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => inner.TryAddAsync(key, value, expiration, ct);

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => inner.SetMaxAsync(key, value, expiration, ct);

        public async Task<long?> GetLongAsync(string key, CancellationToken ct = default)
        {
            if (onBeforeGetLong is not null)
                await onBeforeGetLong(key);
            return await inner.GetLongAsync(key, ct);
        }

        public Task RemoveAsync(string key, CancellationToken ct = default) =>
            inner.RemoveAsync(key, ct);

        public async Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            if (onBeforeRemoveByPrefix is not null)
                await onBeforeRemoveByPrefix(prefix);
            await inner.RemoveByPrefixAsync(prefix, ct);
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            inner.ExistsAsync(key, ct);

        public Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => inner.GetOrCreateAsync(key, factory, expiration, ct);
    }

    private sealed record SampleSelfServiceSettingsCommand : IRequest<Result>, IInvalidatesCache
    {
        public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
    }

    [Fact]
    public async Task SecurityPolicyService_CacheOutage_LoadsAuthoritativeDb_AndPreservesCancellationAndDbFailures()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Identity.PasswordPolicy.MinLength",
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        featureChecker
            .IsEnabledAsync(tenantId, "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var strictSettings = new TenantSettings
        {
            TenantId = tenantId,
            PasswordMinLength = 16,
            Require2FA = true,
        };
        var failDb = false;
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (failDb)
                    throw new InvalidOperationException("SQL read failed");

                return new Tenant
                {
                    Id = tenantId,
                    Name = "Strict Tenant",
                    Code = "STRICT",
                    Settings = strictSettings,
                };
            });

        SecurityPolicyService CreateSut(ICacheService cache) =>
            new(
                tenantRepo,
                featureChecker,
                MsOptions.Create(new SecurityOptions()),
                MsOptions.Create(new JwtOptions()),
                MsOptions.Create(new VerificationSettings()),
                NullLogger<SecurityPolicyService>.Instance,
                cacheService: cache
            );

        // 1. Cache read failure (generation + entry) bypasses cache and loads strict DB policy (16 / Require2FA=true).
        var readFailingCache = new InterceptingCacheService(
            _cacheService,
            onBeforeGetLong: _ => throw new InvalidOperationException("Redis read outage"),
            onBeforeGet: _ => throw new InvalidOperationException("Redis read outage")
        );
        var fromReadOutage = await CreateSut(readFailingCache).GetEffectivePolicyAsync(tenantId);
        fromReadOutage.Password.MinLength.Should().Be(16);
        fromReadOutage.Mfa.Require2FA.Should().BeTrue();

        // 2. Cache write failure returns the already-loaded strict DB policy cleanly.
        var writeFailingCache = new InterceptingCacheService(_cacheService, onBeforeSet: _ =>
            throw new TimeoutException("Redis write timeout")
        );
        var fromWriteOutage = await CreateSut(writeFailingCache).GetEffectivePolicyAsync(tenantId);
        fromWriteOutage.Password.MinLength.Should().Be(16);
        fromWriteOutage.Mfa.Require2FA.Should().BeTrue();

        // 3. Caller cancellation propagates and is NOT masked as a cache outage fallback.
        using var cts = new CancellationTokenSource();
        var cancelingCache = new InterceptingCacheService(_cacheService, onBeforeGetLong: _ =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        });
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateSut(cancelingCache).GetEffectivePolicyAsync(tenantId, cts.Token)
        );

        // 4. Authoritative DB failures still propagate on cache miss.
        failDb = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(new InterceptingCacheService(_cacheService)).GetEffectivePolicyAsync(tenantId)
        );
    }

    [Fact]
    public async Task SecurityPolicyService_InFlightMissDuringSettingsUpdate_NeverRestoresStalePolicy_AndReflectsSelfServiceParentUpdateInChild()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(0);
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), "Identity.2FA.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var parentMinLength = 8;
        var parentReadEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseParentBeforeSetAsync = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var parentGenKey = CacheGenerationFence.BuildTenantSettingsGenerationKey(parentId);
        var parentGenReads = 0;

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(parentId, Arg.Any<CancellationToken>())
            .Returns(_ => new Tenant
            {
                Id = parentId,
                Name = "Parent",
                Code = "PARENT",
                Settings = new TenantSettings
                {
                    TenantId = parentId,
                    PasswordMinLength = parentMinLength,
                },
            });
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(childId, Arg.Any<CancellationToken>())
            .Returns(_ => new Tenant
            {
                Id = childId,
                Name = "Child",
                Code = "CHILD",
                ParentTenantId = parentId,
                Settings = null,
            });

        // Pre-warm child node so child caches its own node pointing to parentId with HasSettings=false.
        var sut = new SecurityPolicyService(
            tenantRepo,
            featureChecker,
            MsOptions.Create(new SecurityOptions()),
            MsOptions.Create(new JwtOptions()),
            MsOptions.Create(new VerificationSettings()),
            NullLogger<SecurityPolicyService>.Instance,
            cacheService: _cacheService
        );
        (await sut.GetEffectivePolicyAsync(childId)).Password.MinLength.Should().Be(8);

        // Evict only parent node so we can run a racing parent miss while child node stays cached.
        await _cacheService.RemoveByPrefixAsync(
            TenantCacheScope.BuildScopedPrefix(parentId, "TenantSettings:")
        );

        var pausedParentCache = new InterceptingCacheService(
            _cacheService,
            onBeforeGetLong: async key =>
            {
                if (
                    string.Equals(key, parentGenKey, StringComparison.Ordinal)
                    && Interlocked.Increment(ref parentGenReads) == 2
                )
                {
                    parentReadEntered.TrySetResult();
                    await releaseParentBeforeSetAsync.Task;
                }
            }
        );
        var racingSut = new SecurityPolicyService(
            tenantRepo,
            featureChecker,
            MsOptions.Create(new SecurityOptions()),
            MsOptions.Create(new JwtOptions()),
            MsOptions.Create(new VerificationSettings()),
            NullLogger<SecurityPolicyService>.Instance,
            cacheService: pausedParentCache
        );

        var staleLoad = racingSut.GetEffectivePolicyAsync(parentId);
        await parentReadEntered.Task;

        // While staleLoad holds MinLength=8, parent executes self-service update (IncludeChildTenants=false -> bumps parent gen + removes parent TenantSettings).
        var selfServiceUser = Substitute.For<ICurrentUser>();
        selfServiceUser.EffectiveTenantId.Returns(parentId);
        selfServiceUser.IncludeChildTenants.Returns(false);
        var cachingBehavior = new CachingBehavior<SampleSelfServiceSettingsCommand, Result>(
            _cacheService,
            selfServiceUser,
            NullLogger<CachingBehavior<SampleSelfServiceSettingsCommand, Result>>.Instance
        );
        var updateResult = await cachingBehavior.Handle(
            new SampleSelfServiceSettingsCommand(),
            () =>
            {
                parentMinLength = 16;
                return Task.FromResult(Result.Success());
            },
            CancellationToken.None
        );
        updateResult.IsSuccess.Should().BeTrue();

        // Release staleLoad holding MinLength=8; generation fence MUST block stale cache repopulation.
        releaseParentBeforeSetAsync.TrySetResult();
        _ = await staleLoad;

        // Both parent and inheriting child MUST immediately reflect MinLength=16.
        (await sut.GetEffectivePolicyAsync(parentId)).Password.MinLength.Should().Be(16);
        (await sut.GetEffectivePolicyAsync(childId)).Password.MinLength.Should().Be(16);
    }
}
