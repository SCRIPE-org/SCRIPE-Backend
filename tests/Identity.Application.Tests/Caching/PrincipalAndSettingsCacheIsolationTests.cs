using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Events;
using Identity.Application.Queries.Admin;
using Identity.Application.Queries.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Caching;

/// <summary>
/// Regression tests verifying narrowed cache invalidation on admin settings, tenant branding,
/// context switching, subscription descendant invalidation, scoped grant stamps, and principal
/// context isolation (<c>GetCurrentPrincipalQueryHandler</c>).
/// </summary>
public sealed class PrincipalAndSettingsCacheIsolationTests : IDisposable
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());

    public void Dispose() => _memoryCache.Dispose();

    [Fact]
    public void UpdateCurrentAdminSettingsCommand_ExcludesGlobalAdminPrefix()
    {
        IInvalidatesCache cmd = new UpdateCurrentAdminSettingsCommand("{}");
        cmd.CachePrefixesToInvalidate.Should().Equal(["AdminSettings:"]);
        cmd.CachePrefixesToInvalidate.Should().NotContain("Admin:");
        cmd.CachePrefixesToInvalidate.Should().NotContain("Tenant:");
    }

    [Fact]
    public void SettingsBrandingAndContextSwitchCommands_ExcludeGlobalTenantAndAdminWipes()
    {
        IInvalidatesCache[] commands =
        [
            new UpdateCurrentTenantSettingsCommand(),
            new UpdateTenantSettingsCommand(Guid.NewGuid().ToString()),
            new DiscardDraftBrandingCommand(),
            new PublishTenantBrandingCommand(1),
            new ResetBrandingToDefaultCommand(ResetType.Published),
            new RollbackTenantSettingsCommand(1),
            new ToggleSafeModeCommand(Guid.NewGuid().ToString(), true),
            new UploadTenantLogoCommand(Guid.NewGuid().ToString(), Stream.Null, "logo.png", 10),
        ];

        foreach (var command in commands)
        {
            command.CachePrefixesToInvalidate.Should().NotContain("Tenant:");
        }

        IInvalidatesCache switchCmd = new SwitchTenantContextCommand(Guid.NewGuid().ToString());
        switchCmd.CachePrefixesToInvalidate.Should().Equal(["AuthorizedNavigation:"]);
        switchCmd.CachePrefixesToInvalidate.Should().NotContain("Tenant:");
        switchCmd.CachePrefixesToInvalidate.Should().NotContain("Admin:");
    }

    [Fact]
    public async Task SubscriptionCacheInvalidationHelper_EvictsParentAndDescendantScopedRoleAndPermissionPrefixes_WithoutBarePrefixSweep()
    {
        var parentId = Guid.NewGuid();
        var childA = Guid.NewGuid();
        var childB = Guid.NewGuid();
        var cache = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var catalog = Substitute.For<IStaticNavigationCatalogInvalidator>();

        await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
            parentId,
            [childA, childB],
            cache,
            navStamp,
            catalog,
            CancellationToken.None
        );

        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={parentId:N}:Roles:", Arg.Any<CancellationToken>());
        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={parentId:N}:Permissions:", Arg.Any<CancellationToken>());
        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={childA:N}:Roles:", Arg.Any<CancellationToken>());
        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={childA:N}:Permissions:", Arg.Any<CancellationToken>());
        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={childB:N}:Roles:", Arg.Any<CancellationToken>());
        await cache
            .Received(1)
            .RemoveByPrefixAsync($"t={childB:N}:Permissions:", Arg.Any<CancellationToken>());

        await cache.DidNotReceive().RemoveByPrefixAsync("Roles:", Arg.Any<CancellationToken>());
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync("Permissions:", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCurrentPrincipalQueryHandler_IsolatesEntriesAcrossDrillDownTenantsHierarchyAndImpersonation()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var impersonatorA = Guid.NewGuid();
        var impersonatorB = Guid.NewGuid();

        var adminRepo = Substitute.For<IAdminRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();
        var securityService = Substitute.For<IAdminSecurityService>();
        var permCache = Substitute.For<IAdminPermissionCache>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var admin = new Identity.Domain.Entities.Admin
        {
            Id = adminId,
            Username = "platform-admin",
            Email = "platform@test.local",
            TenantId = null,
            IsSuperAdmin = true,
            IsActive = true,
            IsAccountActivated = true,
        };
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        mapper
            .Map<AdminResponse>(admin)
            .Returns(
                new AdminResponse(
                    Id: adminId.ToString("N"),
                    Username: "platform-admin",
                    FirstName: "Plat",
                    LastName: "Form",
                    PhoneNumber: null,
                    Email: "platform@test.local",
                    ProfileImageUrl: null,
                    IsActive: true,
                    LastLoginAt: null,
                    CreatedAt: DateTime.UtcNow,
                    ModifiedAt: null,
                    Notes: null,
                    Roles: [],
                    Permissions: [],
                    TenantId: null,
                    TenantName: null,
                    IsSuperAdmin: true,
                    IsProtected: false,
                    IsAccountActivated: true,
                    MustChangePassword: false
                )
            );
        securityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["tenants.drill_down"],
                    null,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var handler = new GetCurrentPrincipalQueryHandler(
            adminRepo,
            currentUser,
            mapper,
            localizer,
            _memoryCache,
            securityService,
            permCache
        );

        currentUser.Id.Returns(adminId);
        currentUser.ClaimTenantId.Returns((Guid?)null);
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsMembershipContext.Returns(false);
        currentUser.IsPersonalAccessToken.Returns(false);

        // 1. Platform admin drilling down into Tenant A (note ClaimTenantId & TenantId mirror platform=null)
        currentUser.EffectiveTenantId.Returns(tenantA);
        currentUser.ContextTenantId.Returns(tenantA);
        currentUser.IncludeChildTenants.Returns(false);
        currentUser.IsImpersonating.Returns(false);
        await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        // 2. Drilling down into Tenant B must NOT reuse Tenant A cache entry
        currentUser.EffectiveTenantId.Returns(tenantB);
        currentUser.ContextTenantId.Returns(tenantB);
        await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        // 3. Switching IncludeChildTenants must NOT reuse flat drill-down entry
        currentUser.IncludeChildTenants.Returns(true);
        await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        // 4. Impersonated session by Impersonator A vs B must NOT reuse cache
        currentUser.IsImpersonating.Returns(true);
        currentUser.ImpersonatorAdminId.Returns(impersonatorA);
        await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        currentUser.ImpersonatorAdminId.Returns(impersonatorB);
        await handler.Handle(new GetCurrentPrincipalQuery(), CancellationToken.None);

        await adminRepo.Received(5).GetWithRolesAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GrantAndRevokeScopedAccess_BumpOperationalScopeStamp_ForTenantScopedAdminGrants()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var grantId = Guid.NewGuid();

        var scopeGrants = Substitute.For<IScopeGrantRepository>();
        var perms = Substitute.For<IPermissionRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var publisher = Substitute.For<IPublisher>();
        var localizer = Substitute.For<ILocalizer>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        ids.TryDecrypt("enc-target").Returns(targetAdminId);
        ids.TryDecrypt("enc-grant").Returns(grantId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-res");

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);

        var targetAdmin = new Identity.Domain.Entities.Admin
        {
            Id = targetAdminId,
            Username = "op-user",
            Email = "op@test.local",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };
        adminRepo
            .GetWithRolesAsync(targetAdminId, Arg.Any<CancellationToken>())
            .Returns(targetAdmin);
        perms
            .GetByCodeAsync("facilities", "view", Arg.Any<CancellationToken>())
            .Returns(
                new Permission
                {
                    Id = permId,
                    Resource = "facilities",
                    Action = "view",
                    IsActive = true,
                }
            );

        var grantHandler = new GrantScopedAccessCommandHandler(
            scopeGrants,
            perms,
            uow,
            currentUser,
            ids,
            permCache,
            publisher,
            localizer,
            adminRepo,
            scopeCacheStamp: scopeStamp
        );

        var grantResult = await grantHandler.Handle(
            new GrantScopedAccessCommand(
                "enc-target",
                "facilities",
                "view",
                "own_tenant",
                "Ops",
                null
            ),
            CancellationToken.None
        );

        grantResult.IsSuccess.Should().BeTrue();
        await scopeStamp
            .Received(1)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());

        scopeGrants
            .GetByIdAsync(grantId, Arg.Any<CancellationToken>())
            .Returns(
                new ScopeGrant
                {
                    Id = grantId,
                    AdminId = targetAdminId,
                    TenantId = tenantId,
                    PermissionId = permId,
                    Scope = "own_tenant",
                    GrantedByAdminId = callerId,
                }
            );

        var revokeHandler = new RevokeScopedAccessCommandHandler(
            scopeGrants,
            uow,
            currentUser,
            ids,
            permCache,
            publisher,
            localizer,
            adminRepo,
            scopeCacheStamp: scopeStamp
        );

        var revokeResult = await revokeHandler.Handle(
            new RevokeScopedAccessCommand("enc-grant"),
            CancellationToken.None
        );

        revokeResult.IsSuccess.Should().BeTrue();
        await scopeStamp
            .Received(2)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GrantScopedAccess_WhenStampBumpThrows_PreservesCommittedGrantIdPublishesEventAndQueuesOutbox()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var scopeGrants = Substitute.For<IScopeGrantRepository>();
        var perms = Substitute.For<IPermissionRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var publisher = Substitute.For<IPublisher>();
        var localizer = Substitute.For<ILocalizer>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        ids.TryDecrypt("enc-target").Returns(targetAdminId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("enc-committed-grant");

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);

        adminRepo
            .GetWithRolesAsync(targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.Admin
                {
                    Id = targetAdminId,
                    Username = "op-user",
                    Email = "op@test.local",
                    TenantId = tenantId,
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
        perms
            .GetByCodeAsync("facilities", "view", Arg.Any<CancellationToken>())
            .Returns(
                new Permission
                {
                    Id = permId,
                    Resource = "facilities",
                    Action = "view",
                    IsActive = true,
                }
            );

        ScopeGrant? persistedGrant = null;
        scopeGrants
            .When(r => r.AddAsync(Arg.Any<ScopeGrant>(), Arg.Any<CancellationToken>()))
            .Do(ci => persistedGrant = ci.Arg<ScopeGrant>());

        scopeStamp
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>())
            .Returns<Task>(_ => Task.FromException(new InvalidOperationException("Redis down")));

        var handler = new GrantScopedAccessCommandHandler(
            scopeGrants,
            perms,
            uow,
            currentUser,
            ids,
            permCache,
            publisher,
            localizer,
            adminRepo,
            scopeCacheStamp: scopeStamp
        );

        var result = await handler.Handle(
            new GrantScopedAccessCommand(
                "enc-target",
                "facilities",
                "view",
                "own_tenant",
                "Ops",
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-committed-grant");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        persistedGrant.Should().NotBeNull();
        persistedGrant!
            .DomainEvents.OfType<ScopedAccessGrantedEvent>()
            .Should()
            .ContainSingle(e => e.AdminId == targetAdminId && e.TenantId == tenantId);

        permCache.Received(1).InvalidateAdmin(targetAdminId);
        await publisher
            .Received(1)
            .Publish(
                Arg.Any<Core.Application.Events.DomainEventNotification<ScopedAccessGrantedEvent>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RevokeScopedAccess_WhenStampBumpFailsAndOnAlreadyRevokedRetry_QueuesOutboxAndRepairsEffects()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var grantId = Guid.NewGuid();

        var scopeGrants = Substitute.For<IScopeGrantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var publisher = Substitute.For<IPublisher>();
        var localizer = Substitute.For<ILocalizer>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        ids.TryDecrypt("enc-grant").Returns(grantId);
        currentUser.Id.Returns(callerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);

        var grant = new ScopeGrant
        {
            Id = grantId,
            AdminId = targetAdminId,
            TenantId = tenantId,
            PermissionId = permId,
            Scope = "own_tenant",
            GrantedByAdminId = callerId,
        };
        scopeGrants.GetByIdAsync(grantId, Arg.Any<CancellationToken>()).Returns(grant);

        scopeStamp
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException(new InvalidOperationException("Redis down")),
                _ => Task.CompletedTask
            );

        var handler = new RevokeScopedAccessCommandHandler(
            scopeGrants,
            uow,
            currentUser,
            ids,
            permCache,
            publisher,
            localizer,
            adminRepo,
            scopeCacheStamp: scopeStamp
        );

        var first = await handler.Handle(
            new RevokeScopedAccessCommand("enc-grant"),
            CancellationToken.None
        );
        first.IsSuccess.Should().BeTrue();
        grant.IsRevoked.Should().BeTrue();
        grant
            .DomainEvents.OfType<ScopedAccessRevokedEvent>()
            .Should()
            .ContainSingle(e => e.AdminId == targetAdminId && e.TenantId == tenantId);
        permCache.Received(1).InvalidateAdmin(targetAdminId);
        await publisher
            .Received(1)
            .Publish(
                Arg.Any<Core.Application.Events.DomainEventNotification<ScopedAccessRevokedEvent>>(),
                Arg.Any<CancellationToken>()
            );

        // Simulate retry when DB row is already revoked and Redis recovered
        var retry = await handler.Handle(
            new RevokeScopedAccessCommand("enc-grant"),
            CancellationToken.None
        );
        retry.IsFailure.Should().BeTrue();
        retry.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        permCache.Received(2).InvalidateAdmin(targetAdminId);
        await scopeStamp
            .Received(2)
            .BumpAsync(targetAdminId, tenantId, Arg.Any<CancellationToken>());
        await publisher
            .Received(2)
            .Publish(
                Arg.Any<Core.Application.Events.DomainEventNotification<ScopedAccessRevokedEvent>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ScopedAccessCacheInvalidationEventHandler_OnGrantedAndRevoked_ReconcilesAllCachesAndStamps()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        var permCache = Substitute.For<IAdminPermissionCache>();
        var scopeStamp = Substitute.For<IOperationalScopeCacheStampService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var cache = Substitute.For<ICacheService>();

        var eventHandler = new ScopedAccessCacheInvalidationEventHandler(
            permCache,
            scopeStamp,
            navStamp,
            cache
        );

        await eventHandler.Handle(
            new Core.Application.Events.DomainEventNotification<ScopedAccessGrantedEvent>(
                new ScopedAccessGrantedEvent(
                    adminId,
                    permId,
                    "own_tenant",
                    callerId,
                    null,
                    tenantId
                )
            ),
            CancellationToken.None
        );
        await eventHandler.Handle(
            new Core.Application.Events.DomainEventNotification<ScopedAccessRevokedEvent>(
                new ScopedAccessRevokedEvent(adminId, permId, callerId, tenantId)
            ),
            CancellationToken.None
        );

        permCache.Received(2).InvalidateAdmin(adminId);
        await navStamp.Received(2).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
        await scopeStamp.Received(2).BumpAsync(adminId, tenantId, Arg.Any<CancellationToken>());
        await cache
            .Received(2)
            .RemoveByPrefixAsync(
                $"t={tenantId:N}:OperationalScopes:",
                Arg.Any<CancellationToken>()
            );
        await cache
            .Received(2)
            .RemoveByPrefixAsync($"t={tenantId:N}:Permissions:", Arg.Any<CancellationToken>());
        await cache
            .Received(2)
            .RemoveByPrefixAsync($"t={tenantId:N}:Admin:", Arg.Any<CancellationToken>());
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync("Permissions:", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubscriptionChangedEventHandler_InvalidatesPlatformScopedRoleCopies_WithoutGlobalSweepOrTouchingUnrelatedTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var saRoleA = Guid.NewGuid();
        var customRoleA = Guid.NewGuid();
        var roleB = Guid.NewGuid();

        var permManager = Substitute.For<ITenantPermissionManager>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var uow = Substitute.For<Core.Domain.Abstractions.IUnitOfWork>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var cache = new InMemorySubscriptionTestCache();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var staticCatalog = Substitute.For<IStaticNavigationCatalogInvalidator>();
        var idEnc = Substitute.For<IIdEncryptionService>();

        idEnc.Encrypt(saRoleA).Returns("enc-sa-role-a");
        idEnc.Encrypt(customRoleA).Returns("enc-custom-role-a");
        idEnc.Encrypt(roleB).Returns("enc-role-b");

        tenantRepo
            .GetByIdAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.Tenant
                {
                    Id = tenantA,
                    Name = "Tenant A",
                    Code = "TA",
                }
            );
        var superAdminRole = new Role
        {
            Id = saRoleA,
            TenantId = tenantA,
            Code = "TA_SUPER_ADMIN",
            NameEn = "SA",
            NameAr = "SA",
            IsTenantSuperAdmin = true,
        };
        roleRepo
            .GetTenantSuperAdminRoleAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);
        roleRepo
            .GetByIdIgnoringFiltersAsync(saRoleA, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);
        roleRepo
            .GetIdsByTenantIgnoringFiltersAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns([saRoleA, customRoleA]);
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns([Guid.NewGuid()]);

        await cache.SetAsync(
            "Roles:permissions:enc-sa-role-a::scope:t=platform;u=p1;opv=0;perm=x",
            "old-sa-perms"
        );
        await cache.SetAsync(
            "Roles:enc-sa-role-a::scope:t=platform;u=p1;opv=0;perm=x",
            "old-sa-role"
        );
        await cache.SetAsync(
            "Roles:permissions:enc-custom-role-a::scope:t=platform;u=p1;opv=0;perm=x",
            "old-custom-perms"
        );
        await cache.SetAsync(
            $"t={tenantA:N}:Roles:permissions:enc-sa-role-a::scope:t={tenantA:N};u=a1",
            "old-ta-perms"
        );
        await cache.SetAsync(
            "Roles:permissions:enc-role-b::scope:t=platform;u=p1;opv=0;perm=x",
            "unrelated-b-platform"
        );
        await cache.SetAsync(
            $"t={tenantB:N}:Roles:permissions:enc-role-b::scope:t={tenantB:N};u=b1",
            "unrelated-b-tenant"
        );

        var handler = new SubscriptionChangedEventHandler(
            permManager,
            tenantPermRepo,
            tenantRepo,
            roleRepo,
            uow,
            permCache,
            NullLogger<SubscriptionChangedEventHandler>.Instance,
            cacheService: cache,
            navCacheStampService: navStamp,
            staticCatalogInvalidator: staticCatalog,
            idEncryption: idEnc
        );

        await handler.Handle(
            new Core.Application.Events.DomainEventNotification<Core.Domain.Events.SubscriptionChangedEvent>(
                new Core.Domain.Events.SubscriptionChangedEvent(
                    tenantA,
                    Guid.NewGuid(),
                    "sports-pro",
                    DateTime.UtcNow.AddDays(30),
                    new Dictionary<string, string> { ["CRM.Enabled"] = "true" },
                    "Active",
                    Guid.NewGuid()
                )
            ),
            CancellationToken.None
        );

        cache.RemovedPrefixes.Should().NotContain("Roles:");
        cache
            .RemovedPrefixes.Should()
            .Contain("Roles:permissions:enc-sa-role-a::scope:t=platform;");
        cache
            .RemovedPrefixes.Should()
            .Contain("Roles:permissions:enc-custom-role-a::scope:t=platform;");
        cache.Keys.Should().NotContain(k => k.Contains("enc-sa-role-a"));
        cache.Keys.Should().NotContain(k => k.Contains("enc-custom-role-a"));
        cache
            .Keys.Should()
            .Contain("Roles:permissions:enc-role-b::scope:t=platform;u=p1;opv=0;perm=x");
        cache
            .Keys.Should()
            .Contain($"t={tenantB:N}:Roles:permissions:enc-role-b::scope:t={tenantB:N};u=b1");
    }

    [Fact]
    public async Task SyncAdminRoles_WhenInheritToChildrenChanges_BumpsAffectedAdminNavigationStamp()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        var adminRepo = Substitute.For<IAdminRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var dataScope = Substitute.For<IDataScopeService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var audit = Substitute.For<IRoleAuditService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var localizer = Substitute.For<ILocalizer>();
        var navStamp = Substitute.For<INavigationCacheStampService>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        ids.TryDecrypt("enc-admin").Returns(adminId);
        ids.TryDecrypt("enc-tenant").Returns(tenantId);
        ids.TryDecrypt("enc-role").Returns(roleId);

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        dataScope
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "target",
                    Email = "target@test.local",
                    IsActive = true,
                    IsAccountActivated = true,
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            AdminId = adminId,
                            RoleId = roleId,
                            TenantId = tenantId,
                            InheritToChildren = false,
                            IsActive = true,
                        },
                    ],
                }
            );
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    Code = "MANAGER",
                },
            ]);
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(ci.Arg<CancellationToken>())
            );

        var handler = new SyncAdminRolesCommandHandler(
            adminRepo,
            roleRepo,
            ids,
            currentUser,
            dataScope,
            uow,
            audit,
            guardian,
            permCache,
            localizer,
            navStamp
        );

        var res = await handler.Handle(
            new SyncAdminRolesCommand(
                "enc-admin",
                [new RoleAssignmentDto("enc-role", "enc-tenant", InheritToChildren: true)],
                "enc-tenant"
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        permCache.Received(1).InvalidateAdmin(adminId);
        await navStamp.Received(1).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubscriptionCacheInvalidationHelper_EvictsPaddedAndNormalizedPlatformRoleTokens_WithoutTouchingUnrelatedRoles()
    {
        var tenantA = Guid.NewGuid();
        var roleA = Guid.NewGuid();
        var otherRole = Guid.NewGuid();
        var cache = new InMemorySubscriptionTestCache();
        var idEnc = Substitute.For<IIdEncryptionService>();

        // Canonical 59-char base64url encoding of 44 bytes (contains '-' and '_', 2 unused bits)
        const string unpaddedToken = "--__AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        const string paddedToken = unpaddedToken + "=";
        const string standardBase64PaddedToken =
            "++//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
        const string nonzeroTrailingBitsToken =
            "--__AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB";
        const string malformedPaddingToken = unpaddedToken + "===";
        const string otherToken = "AQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQE";

        idEnc.Encrypt(roleA).Returns(unpaddedToken);

        new GetRolePermissionsQuery(paddedToken)
            .CacheKey.Should()
            .Be($"Roles:permissions:{unpaddedToken}");
        new GetRoleByIdQuery(paddedToken).CacheKey.Should().Be($"Roles:{unpaddedToken}");
        new GetRolePermissionsQuery(standardBase64PaddedToken)
            .CacheKey.Should()
            .Be($"Roles:permissions:{unpaddedToken}");
        new GetRoleByIdQuery(standardBase64PaddedToken)
            .CacheKey.Should()
            .Be($"Roles:{unpaddedToken}");
        new GetRolePermissionsQuery(nonzeroTrailingBitsToken)
            .CacheKey.Should()
            .Be($"Roles:permissions:{unpaddedToken}");
        new GetRoleByIdQuery(nonzeroTrailingBitsToken)
            .CacheKey.Should()
            .Be($"Roles:{unpaddedToken}");
        new GetRoleByIdQuery(malformedPaddingToken)
            .CacheKey.Should()
            .Be($"Roles:{malformedPaddingToken}");

        await cache.SetAsync(
            $"Roles:permissions:{paddedToken}::scope:t=platform;u=p1",
            "stale-padded-perms"
        );
        await cache.SetAsync($"Roles:{paddedToken}::scope:t=platform;u=p1", "stale-padded-role");
        await cache.SetAsync(
            $"Roles:permissions:{unpaddedToken}::scope:t=platform;u=p1",
            "stale-unpadded-perms"
        );
        await cache.SetAsync($"Roles:{otherToken}::scope:t=platform;u=p1", "unrelated-role");

        await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
            tenantA,
            descendantIds: null,
            cache,
            Substitute.For<INavigationCacheStampService>(),
            Substitute.For<IStaticNavigationCatalogInvalidator>(),
            CancellationToken.None,
            affectedRoleIds: [roleA],
            idEncryption: idEnc
        );

        cache.RemovedPrefixes.Should().NotContain("Roles:");
        cache
            .RemovedPrefixes.Should()
            .Contain($"Roles:permissions:{paddedToken}::scope:t=platform;");
        cache
            .RemovedPrefixes.Should()
            .Contain($"Roles:permissions:{unpaddedToken}::scope:t=platform;");
        cache.Keys.Should().NotContain(k => k.Contains(unpaddedToken));
        cache.Keys.Should().Contain($"Roles:{otherToken}::scope:t=platform;u=p1");
    }

    [Fact]
    public async Task AdminRoleMutations_WhenPersonalNavigationStampThrows_StillCompleteCommittedMutations()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        var adminRepo = Substitute.For<IAdminRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var ids = Substitute.For<IIdEncryptionService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var dataScope = Substitute.For<IDataScopeService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var audit = Substitute.For<IRoleAuditService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var localizer = Substitute.For<ILocalizer>();
        var navStamp = Substitute.For<INavigationCacheStampService>();

        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        ids.TryDecrypt("enc-admin").Returns(adminId);
        ids.TryDecrypt("enc-tenant").Returns(tenantId);
        ids.TryDecrypt("enc-role").Returns(roleId);

        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        dataScope
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            Code = "MANAGER",
        };
        var admin = new Identity.Domain.Entities.Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "target",
            Email = "target@test.local",
            IsActive = true,
            IsAccountActivated = true,
            AdminRoles =
            [
                new AdminRole
                {
                    AdminId = adminId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    IsActive = true,
                },
            ],
        };
        adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .When(r => r.RemoveRolesByScopeAsync(adminId, tenantId, Arg.Any<CancellationToken>()))
            .Do(_ => admin.AdminRoles.Clear());
        adminRepo
            .When(r => r.AddAdminRole(Arg.Any<AdminRole>()))
            .Do(ci => admin.AdminRoles.Add(ci.Arg<AdminRole>()));
        guardian
            .ValidateAdminRoleRemoval(adminId, roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([role]);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.Tenant
                {
                    Id = tenantId,
                    Name = "T",
                    Code = "T",
                }
            );
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(ci.Arg<CancellationToken>())
            );

        navStamp
            .BumpUserAsync(adminId, Arg.Any<CancellationToken>())
            .Returns<Task>(_ =>
                Task.FromException(new InvalidOperationException("Redis unavailable"))
            );

        var syncHandler = new SyncAdminRolesCommandHandler(
            adminRepo,
            roleRepo,
            ids,
            currentUser,
            dataScope,
            uow,
            audit,
            guardian,
            permCache,
            localizer,
            navStamp
        );
        var assignHandler = new AssignRoleToAdminCommandHandler(
            adminRepo,
            roleRepo,
            tenantRepo,
            ids,
            currentUser,
            dataScope,
            uow,
            audit,
            permCache,
            localizer,
            navStamp
        );
        var removeHandler = new RemoveRoleFromAdminCommandHandler(
            adminRepo,
            roleRepo,
            ids,
            currentUser,
            dataScope,
            uow,
            audit,
            permCache,
            localizer,
            navStamp
        );

        (
            await syncHandler.Handle(
                new SyncAdminRolesCommand("enc-admin", [], "enc-tenant"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await assignHandler.Handle(
                new AssignRoleToAdminCommand("enc-admin", "enc-role", "enc-tenant"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await removeHandler.Handle(
                new RemoveRoleFromAdminCommand("enc-admin", "enc-role", "enc-tenant"),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();

        permCache.Received(3).InvalidateAdmin(adminId);
        await navStamp.Received(3).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
    }

    private sealed class InMemorySubscriptionTestCache : ICacheService
    {
        private readonly Dictionary<string, object> _store = new();
        public ICollection<string> Keys => _store.Keys;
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
        ) => Task.FromResult(value);

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult<long?>(null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.Remove(key);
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
                _store.Remove(k);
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
            if (_store.TryGetValue(key, out var val) && val is T typed)
                return typed;
            var created = await factory();
            _store[key] = created;
            return created;
        }
    }
}
