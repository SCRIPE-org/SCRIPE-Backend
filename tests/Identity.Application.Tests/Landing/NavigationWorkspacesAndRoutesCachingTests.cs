using System.Collections.Concurrent;
using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Menu;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Landing;

public sealed class NavigationWorkspacesAndRoutesCachingTests
{
    private sealed class InMemoryTestCacheService : ICacheService
    {
        public readonly ConcurrentDictionary<string, object?> Entries = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            where T : class
        {
            if (Entries.TryGetValue(key, out var value) && value is T typed)
                return Task.FromResult<T?>(typed);
            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default
        )
            where T : class
        {
            Entries[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default
        )
            where T : class => Task.FromResult(Entries.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default
        )
        {
            var next =
                Entries.TryGetValue(key, out var existing) && existing is long current
                    ? Math.Max(current, value)
                    : value;
            Entries[key] = next;
            return Task.FromResult(next);
        }

        public Task<long?> GetLongAsync(
            string key,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                Entries.TryGetValue(key, out var existing) && existing is long value
                    ? (long?)value
                    : null
            );

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            Entries.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(
            string prefix,
            CancellationToken cancellationToken = default
        )
        {
            foreach (
                var key in Entries.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
            )
                Entries.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Entries.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default
        )
            where T : class
        {
            if (Entries.TryGetValue(key, out var existing) && existing is T typed)
                return typed;

            var created = await factory();
            Entries[key] = created;
            return created;
        }
    }

    [Fact]
    public void NavigationQueries_ImplementAuthorizedNavigationICacheableContract()
    {
        var workspacesQuery = new GetAuthorizedWorkspacesQuery();
        var routesQuery = new GetAuthorizedRoutesQuery();
        var workspaceSlugClashQuery = new GetAuthorizedNavigationQuery("workspaces");
        var internalSlugClashQuery = new GetAuthorizedNavigationQuery("__workspaces__");

        workspacesQuery.Should().BeAssignableTo<ICacheable>();
        routesQuery.Should().BeAssignableTo<ICacheable>();

        ((ICacheable)workspacesQuery).CacheKey.Should().Be("AuthorizedNavigation:__workspaces__");
        ((ICacheable)routesQuery).CacheKey.Should().Be("AuthorizedNavigation:__routes__");
        ((ICacheable)workspaceSlugClashQuery)
            .CacheKey.Should()
            .Be("AuthorizedNavigation:ws:workspaces");
        ((ICacheable)internalSlugClashQuery)
            .CacheKey.Should()
            .Be("AuthorizedNavigation:ws:__workspaces__");
        ((ICacheable)workspacesQuery).Expiration.Should().Be(TimeSpan.FromMinutes(2));
        ((ICacheable)routesQuery).Expiration.Should().Be(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task GetAuthorizedWorkspaces_ReturnsUnpinned_WhenNoPersistedPins_WithZeroWrites()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();

        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();

        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.ContextTenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(true);
        currentUser.IsImpersonating.Returns(false);

        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        featureChecker
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        wsRepo
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<Workspace>
                {
                    new()
                    {
                        Id = workspaceId,
                        Key = "crm",
                        NameEn = "CRM",
                        NameAr = "إدارة العملاء",
                        Icon = "Users",
                        HomeRoute = "/crm",
                        SortOrder = 1,
                        IsEnabled = true,
                        Type = WorkspaceType.Module,
                    },
                }
            );
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<MenuItem>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        WorkspaceId = workspaceId,
                        Slug = "crm-leads",
                        NameEn = "Leads",
                        NameAr = "العملاء المحتملين",
                        Href = "/crm/leads",
                        Order = 1,
                        IsActive = true,
                        FeatureFlag = null,
                        Resource = null,
                    },
                }
            );

        pinRepo
            .GetByAdminIdAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AdminWorkspacePin>());

        var handler = new GetAuthorizedWorkspacesQueryHandler(
            wsRepo,
            menuRepo,
            currentUser,
            featureChecker,
            idEncryption,
            pinRepo
        );

        // Case 1: Fresh admin with no persisted pins gets IsPinned = false with zero writes
        var freshResult = await handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );
        freshResult.IsSuccess.Should().BeTrue();
        freshResult.Value.Should().ContainSingle();
        freshResult.Value![0].IsPinned.Should().BeFalse();
        freshResult.Value![0].PinSortOrder.Should().BeNull();
        await pinRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
        await pinRepo
            .DidNotReceive()
            .HasAnyPinsAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());

        // Case 2: Explicitly persisted pin returns IsPinned = true with its sort order
        pinRepo
            .GetByAdminIdAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns([AdminWorkspacePin.Create(adminId, tenantId, workspaceId, sortOrder: 10)]);
        var pinnedResult = await handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );
        pinnedResult.IsSuccess.Should().BeTrue();
        pinnedResult.Value.Should().ContainSingle();
        pinnedResult.Value![0].IsPinned.Should().BeTrue();
        pinnedResult.Value![0].PinSortOrder.Should().Be(10);
    }

    [Fact]
    public async Task CachingBehavior_CachesWorkspacesAcrossCallsAndIsolatesAcrossUsersAndTenants()
    {
        var cache = new InMemoryTestCacheService();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userA = Guid.NewGuid();

        var activeTenant = tenantA;
        var activeUser = userA;
        var isImpersonating = false;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(_ => activeUser);
        currentUser.TenantId.Returns(_ => activeTenant);
        currentUser.EffectiveTenantId.Returns(_ => activeTenant);
        currentUser.IsImpersonating.Returns(_ => isImpersonating);

        var behavior = new CachingBehavior<
            GetAuthorizedWorkspacesQuery,
            Result<IReadOnlyList<WorkspaceStub>>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedWorkspacesQuery, Result<IReadOnlyList<WorkspaceStub>>>
            >.Instance
        );

        var invocations = 0;
        var query = new GetAuthorizedWorkspacesQuery();

        Task<Result<IReadOnlyList<WorkspaceStub>>> Next()
        {
            invocations++;
            return Task.FromResult(
                Result.Success<IReadOnlyList<WorkspaceStub>>(
                    new List<WorkspaceStub>
                    {
                        new(
                            WorkspaceId: $"ws-{invocations}",
                            WorkspaceKey: "crm",
                            WorkspaceNameEn: "CRM",
                            WorkspaceNameAr: "العملاء",
                            WorkspaceIcon: "Users",
                            WorkspaceSortOrder: 1,
                            ColorHue: null,
                            ColorChroma: null,
                            WorkspaceType: "Module"
                        ),
                    }
                )
            );
        }

        // Cold call hits handler once
        var r1 = await behavior.Handle(query, Next, CancellationToken.None);
        // Warm call reuses cached response (0 additional invocations)
        var r2 = await behavior.Handle(query, Next, CancellationToken.None);
        invocations.Should().Be(1);
        r2.Value![0].WorkspaceId.Should().Be(r1.Value![0].WorkspaceId);

        // Tenant switch misses cache cleanly
        activeTenant = tenantB;
        var r3 = await behavior.Handle(query, Next, CancellationToken.None);
        invocations.Should().Be(2);
        r3.Value![0].WorkspaceId.Should().Be("ws-2");

        // Impersonation state misses cache cleanly
        isImpersonating = true;
        var r4 = await behavior.Handle(query, Next, CancellationToken.None);
        invocations.Should().Be(3);
        r4.Value![0].WorkspaceId.Should().Be("ws-3");
    }

    [Fact]
    public async Task BootstrapAdminPinsCommandHandler_BatchesFeatureFlagsOnceInsteadOfLoopingIsEnabledAsync()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var wsId1 = Guid.NewGuid();
        var wsId2 = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.Permissions.Returns(["crm.leads.view", "hrms.staff.view"]);

        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();

        pinRepo.HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(false);
        wsRepo
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<Workspace>
                {
                    new()
                    {
                        Id = wsId1,
                        Key = "crm",
                        NameEn = "CRM",
                        NameAr = "إدارة العملاء",
                        HomeRoute = "/crm",
                        SortOrder = 1,
                        IsEnabled = true,
                        Type = WorkspaceType.Module,
                        FeatureFlag = "CRM.Enabled",
                    },
                    new()
                    {
                        Id = wsId2,
                        Key = "hrms",
                        NameEn = "HRMS",
                        NameAr = "الموارد البشرية",
                        HomeRoute = "/hrms",
                        SortOrder = 2,
                        IsEnabled = true,
                        Type = WorkspaceType.Module,
                        FeatureFlag = "Hrms.Enabled",
                    },
                }
            );
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<MenuItem>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        WorkspaceId = wsId1,
                        Slug = "crm-leads",
                        NameEn = "Leads",
                        NameAr = "العملاء",
                        Href = "/crm/leads",
                        Order = 1,
                        IsActive = true,
                        Resource = "crm.leads",
                        FeatureFlag = "CRM.Enabled",
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        WorkspaceId = wsId2,
                        Slug = "hrms-staff",
                        NameEn = "Staff",
                        NameAr = "الموظفين",
                        Href = "/hrms/staff",
                        Order = 2,
                        IsActive = true,
                        Resource = "hrms.staff",
                        FeatureFlag = "Hrms.Enabled",
                    },
                }
            );

        featureChecker
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(["CRM.Enabled"], StringComparer.OrdinalIgnoreCase));

        var handler = new BootstrapAdminPinsCommandHandler(
            currentUser,
            wsRepo,
            menuRepo,
            pinRepo,
            uow,
            featureChecker
        );

        var result = await handler.Handle(new BootstrapAdminPinsCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeTrue();
        await featureChecker
            .Received(1)
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<string>>(f =>
                    f.Contains("CRM.Enabled") && f.Contains("Hrms.Enabled")
                ),
                Arg.Any<CancellationToken>()
            );
        await featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
