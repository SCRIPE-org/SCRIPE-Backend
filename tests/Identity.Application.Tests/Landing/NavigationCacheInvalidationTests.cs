using System.Collections.Concurrent;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Menu;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Regression tests for AuthorizedNavigation cache invalidation, DrillDown vs MembershipMode
/// cache key isolation, and conditional BootstrapAdminPins invalidation.
/// </summary>
public sealed class NavigationCacheInvalidationTests
{
    [Fact]
    public async Task CachingBehavior_BuildScopedCacheKey_DifferentiatesDrillDownAndMembershipContext()
    {
        var cache = Substitute.For<ICacheService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsAdmin.Returns(true);

        var behavior = new CachingBehavior<
            GetAuthorizedNavigationQuery,
            Result<AuthorizedNavigationResponse>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
            >.Instance
        );

        var expected = Result<AuthorizedNavigationResponse>.Success(
            new AuthorizedNavigationResponse(
                [],
                [],
                [],
                [],
                new Dictionary<string, IReadOnlyList<string>>(),
                []
            )
        );

        currentUser.IsMembershipContext.Returns(false);
        await behavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(expected),
            CancellationToken.None
        );

        currentUser.IsMembershipContext.Returns(true);
        await behavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(expected),
            CancellationToken.None
        );

        var capturedKeys = cache
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ICacheService.SetAsync))
            .Select(c => (string)c.GetArguments()[0]!)
            .ToList();

        capturedKeys.Should().HaveCount(2);
        capturedKeys[0].Should().Contain(";m=0");
        capturedKeys[1].Should().Contain(";m=1");
        capturedKeys[0].Should().NotBe(capturedKeys[1]);
    }

    [Fact]
    public void IdentityNavigationAffectingCommands_UseTargetedOrScopedInvalidation_NotPersonalPrefixWipes()
    {
        IInvalidatesCache assignPerms = new AssignPermissionsToRoleCommand(
            "r-1",
            Array.Empty<PermissionAssignment>()
        );
        IInvalidatesCache changePwd = new ChangeAdminPasswordCommand("a-1", "old", "NewPass1!");
        IInvalidatesCache saveOverride = new SaveMenuOverrideCommand(
            Guid.NewGuid(),
            MenuOverrideScope.Tenant,
            null,
            null,
            null,
            null,
            true
        );
        IInvalidatesCache deleteOverride = new DeleteMenuOverrideCommand(Guid.NewGuid());
        IInvalidatesCache togglePin = new ToggleWorkspacePinCommand("crm");
        IInvalidatesCache updatePrefs = new UpdateAccountPreferencesCommand(
            new UpdateAccountPreferencesRequest()
        );

        // Role/security commands still declare AuthorizedNavigation: (converted to nav:v:t / nav:v:g stamps by CachingBehavior)
        assignPerms.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
        changePwd.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");

        // Personal & override commands use direct per-user / per-tenant stamp bumps, never global prefix wipes
        saveOverride.CachePrefixesToInvalidate.Should().NotContain("AuthorizedNavigation:");
        deleteOverride.CachePrefixesToInvalidate.Should().NotContain("AuthorizedNavigation:");
        togglePin.CachePrefixesToInvalidate.Should().NotContain("AuthorizedNavigation:");
        updatePrefs.CachePrefixesToInvalidate.Should().NotContain("AuthorizedNavigation:");
    }

    [Fact]
    public async Task BootstrapAdminPinsCommand_DoesNotFlushCacheOnNoOps_AndBumpsPerUserStampOnlyWhenPinInserted()
    {
        typeof(BootstrapAdminPinsCommand)
            .IsAssignableTo(typeof(IInvalidatesCache))
            .Should()
            .BeFalse();

        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var wsId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        var workspaceRepo = Substitute.For<IWorkspaceRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        var cache = Substitute.For<ICacheService>();

        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(true);
        currentUser.Permissions.Returns(Array.Empty<string>());

        var handler = new BootstrapAdminPinsCommandHandler(
            currentUser,
            workspaceRepo,
            menuRepo,
            pinRepo,
            uow,
            features,
            cache
        );

        // 1. Impersonation no-op -> returns false, zero stamp bump or prefix flush
        currentUser.IsImpersonating.Returns(true);
        var impResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        impResult.IsSuccess.Should().BeTrue();
        impResult.Value.Should().BeFalse();
        await cache
            .DidNotReceive()
            .SetMaxAsync(
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // 2. Existing pins no-op -> returns false, zero stamp bump or prefix flush
        currentUser.IsImpersonating.Returns(false);
        pinRepo.HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var existingResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        existingResult.IsSuccess.Should().BeTrue();
        existingResult.Value.Should().BeFalse();
        await cache
            .DidNotReceive()
            .SetMaxAsync(
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // 3. New pin persisted -> bumps per-user nav stamp, never wipes global AuthorizedNavigation prefix
        pinRepo.HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(false);
        workspaceRepo
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([
                new Workspace
                {
                    Id = wsId,
                    Key = "admin",
                    NameEn = "Admin",
                    NameAr = "الإدارة",
                    Type = WorkspaceType.Admin,
                    ContextScope = WorkspaceContextScope.Both,
                    SortOrder = 1,
                    IsEnabled = true,
                },
            ]);

        var insertedResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        insertedResult.IsSuccess.Should().BeTrue();
        insertedResult.Value.Should().BeTrue();
        await cache
            .Received(1)
            .SetMaxAsync(
                $"nav:v:u:{adminId:N}",
                Arg.Any<long>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync("AuthorizedNavigation:", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CachingBehavior_BuildScopedCacheKey_DifferentiatesImpMcpAndPatScopes_AndStampsLandingTargets()
    {
        var cache = new InMemoryRecordingCacheService();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsAdmin.Returns(true);
        currentUser.Permissions.Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var navBehavior = new CachingBehavior<
            GetAuthorizedNavigationQuery,
            Result<AuthorizedNavigationResponse>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
            >.Instance
        );
        var targetsBehavior = new CachingBehavior<FakeLandingTargetsQuery, Result<string>>(
            cache,
            currentUser,
            NullLogger<CachingBehavior<FakeLandingTargetsQuery, Result<string>>>.Instance
        );

        var okNav = Result<AuthorizedNavigationResponse>.Success(
            new AuthorizedNavigationResponse(
                [],
                [],
                [],
                [],
                new Dictionary<string, IReadOnlyList<string>>(),
                []
            )
        );

        // Baseline interactive session
        currentUser.IsImpersonating.Returns(false);
        currentUser.MustChangePassword.Returns(false);
        currentUser.IsPersonalAccessToken.Returns(false);
        await navBehavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(okNav),
            CancellationToken.None
        );

        // Impersonating another admin -> imp={impersonatorId}
        var impersonatorId = Guid.NewGuid();
        currentUser.IsImpersonating.Returns(true);
        currentUser.ImpersonatorAdminId.Returns(impersonatorId);
        await navBehavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(okNav),
            CancellationToken.None
        );

        // MustChangePassword -> mcp=1
        currentUser.IsImpersonating.Returns(false);
        currentUser.ImpersonatorAdminId.Returns((Guid?)null);
        currentUser.MustChangePassword.Returns(true);
        await navBehavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(okNav),
            CancellationToken.None
        );

        // PAT session with two different permission scopes
        currentUser.MustChangePassword.Returns(false);
        currentUser.IsPersonalAccessToken.Returns(true);
        currentUser.PatScopeKey.Returns((string?)null);
        currentUser.Permissions.Returns(
            new HashSet<string>(["crm.leads.view", "users.read"], StringComparer.OrdinalIgnoreCase)
        );
        await navBehavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(okNav),
            CancellationToken.None
        );

        currentUser.Permissions.Returns(
            new HashSet<string>(["crm.leads.view"], StringComparer.OrdinalIgnoreCase)
        );
        await navBehavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(okNav),
            CancellationToken.None
        );

        // Any query with AuthorizedNavigation: prefix (e.g. GetLandingTargetsQuery) participates in ;navv= stamping
        await targetsBehavior.Handle(
            new FakeLandingTargetsQuery(),
            () => Task.FromResult(Result.Success("ok")),
            CancellationToken.None
        );

        var navKeys = cache
            .SetKeys.Where(k => k.StartsWith("AuthorizedNavigation:__bootstrap__"))
            .ToList();
        navKeys.Should().HaveCount(5);
        navKeys.Distinct().Should().HaveCount(5);
        navKeys[0].Should().Contain(";imp=0;mcp=0;pat=0;navv=");
        navKeys[1].Should().Contain($";imp={impersonatorId:N};mcp=0;pat=0;navv=");
        navKeys[2].Should().Contain(";imp=0;mcp=1;pat=0;navv=");
        navKeys[3].Should().Contain(";pat=");
        navKeys[3].Should().NotContain(";pat=0;");
        navKeys[4].Should().NotBe(navKeys[3]);

        cache
            .SetKeys.Should()
            .Contain(k =>
                k.StartsWith("AuthorizedNavigation:landing-targets:self::scope:")
                && k.Contains(";navv=")
            );
    }

    [Fact]
    public async Task CachingBehavior_AuthorizedNavigation_EvaluatesRedirectPostCache_WithoutCacheBloat_AndPreservesTier0Gate()
    {
        var cache = new InMemoryRecordingCacheService();
        var currentUser = Substitute.For<ICurrentUser>();
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsAdmin.Returns(true);
        currentUser.Permissions.Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var handlerCalls = 0;
        var seenRedirects = new List<string?>();
        var nextHandler = Substitute.For<
            IRequestHandler<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
        >();
        nextHandler
            .Handle(Arg.Any<GetAuthorizedNavigationQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                handlerCalls++;
                var req = ci.Arg<GetAuthorizedNavigationQuery>();
                seenRedirects.Add(req.Redirect);

                return Task.FromResult(
                    Result.Success(
                        new AuthorizedNavigationResponse(
                            MenuItems: [],
                            Routes: ["/overview"],
                            WorkspaceGroups: [],
                            AuthorizedRoutes: ["/overview", "/crm/leads", "/hrms/employees"],
                            WorkspaceRouteMap: new Dictionary<string, IReadOnlyList<string>>(
                                StringComparer.OrdinalIgnoreCase
                            )
                            {
                                ["crm"] = ["/crm/leads"],
                                ["hrms"] = ["/hrms/employees"],
                            },
                            RouteDescriptors:
                            [
                                new AuthorizedRouteDescriptor(
                                    "/crm/leads",
                                    MenuAccessState.Authorized,
                                    "crm",
                                    null,
                                    true
                                ),
                                new AuthorizedRouteDescriptor(
                                    "/hrms/employees",
                                    MenuAccessState.Authorized,
                                    "hrms",
                                    null,
                                    true
                                ),
                            ],
                            Landing: new LandingResolutionDto(
                                "workspace_home",
                                "/overview",
                                "overview",
                                "PlatformDefault",
                                false,
                                null
                            )
                        )
                    )
                );
            });

        var sp = new ServiceCollection()
            .AddSingleton(currentUser)
            .AddSingleton(nextHandler)
            .AddScoped<
                ICachePostProcessor<
                    GetAuthorizedNavigationQuery,
                    Result<AuthorizedNavigationResponse>
                >,
                NavigationRedirectPostProcessor
            >()
            .BuildServiceProvider();

        using var scope = sp.CreateScope();
        var behavior = new CachingBehavior<
            GetAuthorizedNavigationQuery,
            Result<AuthorizedNavigationResponse>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
            >.Instance,
            scope.ServiceProvider
        );

        // 1. Cold miss with ?redirect=/crm/leads -> caches ONLY normalized base entry (Redirect=null) and returns ExplicitDeepLink
        var res1 = await behavior.Handle(
            new GetAuthorizedNavigationQuery(Redirect: "/crm/leads"),
            () =>
                nextHandler.Handle(
                    new GetAuthorizedNavigationQuery(Redirect: "/crm/leads"),
                    CancellationToken.None
                ),
            CancellationToken.None
        );
        res1.IsSuccess.Should().BeTrue();
        res1.Value.Landing!.Route.Should().Be("/crm/leads");
        res1.Value.Landing.WorkspaceKey.Should().Be("crm");
        res1.Value.Landing.SourceReason.Should().Be("ExplicitDeepLink");
        handlerCalls.Should().Be(1);
        seenRedirects.Should().Equal((string?)null);

        // 2. Cache hit with different ?redirect=/hrms/employees -> 0 extra handler calls, reuses single cached entry!
        var res2 = await behavior.Handle(
            new GetAuthorizedNavigationQuery(Redirect: "/hrms/employees"),
            () => throw new InvalidOperationException("Should hit cache"),
            CancellationToken.None
        );
        res2.Value.Landing!.Route.Should().Be("/hrms/employees");
        res2.Value.Landing.WorkspaceKey.Should().Be("hrms");
        handlerCalls.Should().Be(1);
        cache.SetKeys.Count(k => k.StartsWith("AuthorizedNavigation:__bootstrap__")).Should().Be(1);

        // 3. Unauthorized ?redirect=/forbidden/page -> falls back to cached base landing (/overview)
        var res3 = await behavior.Handle(
            new GetAuthorizedNavigationQuery(Redirect: "/forbidden/page"),
            () => throw new InvalidOperationException("Should hit cache"),
            CancellationToken.None
        );
        res3.Value.Landing!.Route.Should().Be("/overview");
        res3.Value.Landing.SourceReason.Should().Be("PlatformDefault");

        // 4. Tier 0 security gate strictly beats Tier 1 ?redirect= post-cache
        currentUser.MustChangePassword.Returns(true);
        var gatedNext = Substitute.For<
            IRequestHandler<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
        >();
        gatedNext
            .Handle(Arg.Any<GetAuthorizedNavigationQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AuthorizedNavigationResponse(
                        [],
                        [],
                        [],
                        ["/crm/leads"],
                        new Dictionary<string, IReadOnlyList<string>> { ["crm"] = ["/crm/leads"] },
                        [
                            new AuthorizedRouteDescriptor(
                                "/crm/leads",
                                MenuAccessState.Authorized,
                                "crm",
                                null,
                                true
                            ),
                        ],
                        new LandingResolutionDto(
                            "gate",
                            "/account/security/change-password",
                            null,
                            "MustChangePasswordGate",
                            true,
                            null
                        )
                    )
                )
            );
        var gatedSp = new ServiceCollection()
            .AddSingleton(currentUser)
            .AddSingleton(gatedNext)
            .AddScoped<
                ICachePostProcessor<
                    GetAuthorizedNavigationQuery,
                    Result<AuthorizedNavigationResponse>
                >,
                NavigationRedirectPostProcessor
            >()
            .BuildServiceProvider();
        using var gatedScope = gatedSp.CreateScope();
        var gatedBehavior = new CachingBehavior<
            GetAuthorizedNavigationQuery,
            Result<AuthorizedNavigationResponse>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
            >.Instance,
            gatedScope.ServiceProvider
        );

        var gatedRes = await gatedBehavior.Handle(
            new GetAuthorizedNavigationQuery(Redirect: "/crm/leads"),
            () => throw new InvalidOperationException("Direct handler expected"),
            CancellationToken.None
        );
        gatedRes.Value.Landing!.TargetKind.Should().Be("gate");
        gatedRes.Value.Landing.Route.Should().Be("/account/security/change-password");
    }

    [Fact]
    public async Task MenuOverridesPinsAndRoleMutations_UseScopedNavStamps_NeverGlobalPrefixWipe()
    {
        var cache = new InMemoryRecordingCacheService();
        var stampService = new NavigationCacheStampService(cache);
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var menuItemId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsAdmin.Returns(true);
        currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        menuRepo
            .GetByIdAsync(menuItemId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = menuItemId,
                    Slug = "leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Order = 1,
                }
            );

        var saveHandler = new SaveMenuOverrideCommandHandler(
            overrideRepo,
            menuRepo,
            currentUser,
            uow,
            localizer,
            stampService
        );

        await saveHandler.Handle(
            new SaveMenuOverrideCommand(
                menuItemId,
                MenuOverrideScope.User,
                null,
                null,
                null,
                null,
                true
            ),
            CancellationToken.None
        );
        cache.LongBumps.Should().Contain(k => k == $"nav:v:u:{adminId:N}");

        cache.LongBumps.Clear();
        await saveHandler.Handle(
            new SaveMenuOverrideCommand(
                menuItemId,
                MenuOverrideScope.Tenant,
                null,
                null,
                null,
                null,
                true
            ),
            CancellationToken.None
        );
        cache.LongBumps.Should().Contain(k => k == $"nav:v:t:{tenantId:N}");
        cache.RemovedPrefixes.Should().NotContain("AuthorizedNavigation:");

        var deleteHandler = new DeleteMenuOverrideCommandHandler(
            overrideRepo,
            currentUser,
            uow,
            localizer,
            stampService
        );
        overrideRepo
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new TenantMenuOverride
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = menuItemId,
                    Scope = MenuOverrideScope.User,
                    AdminId = adminId,
                    TenantId = tenantId,
                }
            );
        cache.LongBumps.Clear();
        await deleteHandler.Handle(
            new DeleteMenuOverrideCommand(Guid.NewGuid()),
            CancellationToken.None
        );
        cache.LongBumps.Should().Contain(k => k == $"nav:v:u:{adminId:N}");

        // ToggleWorkspacePin bumps per-user nav stamp on pin without wiping global caches
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var crmWsId = Guid.NewGuid();
        wsRepo
            .GetByKeyAsync("crm", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = crmWsId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                }
            );
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    WorkspaceId = crmWsId,
                    Order = 1,
                    IsActive = true,
                },
            ]);
        var pinHandler = new ToggleWorkspacePinCommandHandler(
            currentUser,
            wsRepo,
            pinRepo,
            menuRepo,
            uow,
            features,
            localizer,
            stampService
        );
        cache.LongBumps.Clear();
        var pinRes = await pinHandler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );
        pinRes.IsSuccess.Should().BeTrue();
        cache.LongBumps.Should().Contain(k => k == $"nav:v:u:{adminId:N}");
        cache.RemovedPrefixes.Should().NotContain("AuthorizedNavigation:");

        // Role permission assignment invalidates nav via CachingBehavior -> nav:v:t:{tenantId} (or nav:v:g for platform), never RemoveByPrefix
        var roleInvalidatorBehavior = new CachingBehavior<
            AssignPermissionsToRoleCommand,
            Result<bool>
        >(
            cache,
            currentUser,
            NullLogger<CachingBehavior<AssignPermissionsToRoleCommand, Result<bool>>>.Instance
        );
        cache.LongBumps.Clear();
        cache.RemovedPrefixes.Clear();
        currentUser.IncludeChildTenants.Returns(false);
        await roleInvalidatorBehavior.Handle(
            new AssignPermissionsToRoleCommand("r-1", Array.Empty<PermissionAssignment>()),
            () => Task.FromResult(Result.Success(true)),
            CancellationToken.None
        );
        cache.LongBumps.Should().Contain($"nav:v:t:{tenantId:N}");
        cache.RemovedPrefixes.Should().NotContain("AuthorizedNavigation:");
    }

    private sealed record FakeLandingTargetsQuery : ICacheable
    {
        public string CacheKey => "AuthorizedNavigation:landing-targets:self";
    }

    private sealed class InMemoryRecordingCacheService : ICacheService
    {
        private readonly ConcurrentDictionary<string, object> _store = new();
        private readonly ConcurrentDictionary<string, long> _longs = new();
        public List<string> SetKeys { get; } = [];
        public List<string> RemovedPrefixes { get; } = [];
        public List<string> LongBumps { get; } = [];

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
        )
        {
            LongBumps.Add(key);
            var updated = _longs.AddOrUpdate(key, value, (_, existing) =>
                Math.Max(existing, value)
            );
            return Task.FromResult(updated);
        }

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
                var key in _store
                    .Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    .ToList()
            )
                _store.TryRemove(key, out _);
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
