using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Events;
using Identity.Application.Queries.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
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
}
