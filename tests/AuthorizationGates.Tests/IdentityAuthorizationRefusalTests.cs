using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Application.Commands.DashboardPreset;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Tenant;
using Identity.Application.Queries.DashboardPreset;
using Identity.Application.Queries.Tenant;
using Identity.Application.Queries.Workspace;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the Identity surfaces where an authority mistake is most expensive:
/// destroying a tenant hierarchy, revoking another admin's device, and rewriting what a tenant's
/// admins can navigate to.
///
/// <para>
/// <b>Why these three and not others.</b> Each one is irreversible or privilege-shaped, and each
/// re-checks authority in its own handler rather than relying only on the controller attribute --
/// so each has a guard that could be deleted with every existing test still green:
/// </para>
/// <list type="bullet">
///   <item><description>
///     <c>DeleteTenantCommandHandler</c> cascade-deletes an entire tenant subtree along with its
///     admins, roles and users. Its second gate (<c>tenants.cascade_delete</c>) is what separates
///     "delete this tenant" from "delete this tenant and everything under it".
///   </description></item>
///   <item><description>
///     <c>RevokeDeviceCommandHandler</c> is the enforcement point for device revocation, which the
///     security rules call out by name. Revoking someone else's device is a denial-of-access
///     primitive; the ownership gate is the only thing standing between any authenticated caller
///     and every registered device in the system, since the device id is the only input.
///   </description></item>
///   <item><description>
///     <c>SaveMenuOverrideCommandHandler</c> and <c>DeleteMenuOverrideCommandHandler</c> decide
///     what an entire tenant's admins can see and reach. Their gates are per-scope -- a personal
///     override and a tenant-wide one need different permissions -- which is exactly the kind of
///     distinction a blanket-permissive caller erases.
///   </description></item>
/// </list>
///
/// <para>
/// <b>Two of these handlers are the vacuous-assertion trap in the flesh</b>, and the tests are
/// written around it. <c>DeleteTenantCommandHandler</c> returns
/// <c>ErrorCodes.Forbidden</c> from <i>two</i> different refusals -- a plan feature gate and the
/// permission gate -- and <c>DeleteMenuOverrideCommandHandler</c> returns it from <i>three</i>.
/// Asserting only <c>Error.Code == Forbidden</c> would pass if the permission gate were deleted
/// and any other refusal happened to fire, certifying a bypass. So every assertion below pins the
/// localization key as well, which is unique per refusal, and the positive controls assert the
/// specific key is <i>absent</i> rather than that the call succeeded.
/// </para>
/// </summary>
public sealed class IdentityAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherAdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Tenant cascade delete ───────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteTenantCommandHandler),
        "tenants.cascade_delete gates destroying a tenant's descendants along with it"
    )]
    public async Task CascadeDeleteTenant_ShouldRefuse_WithoutTheCascadeDeletePermission()
    {
        // Holds tenants.delete, so the plain delete path is open to this caller. The only thing
        // missing is the separate cascade permission -- which is the whole distinction under test.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.delete");

        var result = await BuildDeleteTenantHandler(caller, TenantWithOneChild())
            .Handle(
                new DeleteTenantCommand(TenantA.ToString(), CascadeChildren: true),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // The load-bearing half of the assertion. This handler has a second Forbidden -- the plan
        // feature gate -- and without pinning the key, deleting the permission gate would leave
        // this test green the moment any other refusal fired.
        result.Error.Message.Should().Be("tenant.cascadeDeletePermissionRequired");
    }

    [Fact]
    public async Task CascadeDeleteTenant_ShouldReachPastTheGate_WithTheCascadeDeletePermission()
    {
        // The positive control. Same caller, same tenant, same command -- one extra permission.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.delete", "tenants.cascade_delete");

        var result = await BuildDeleteTenantHandler(caller, TenantWithOneChild())
            .Handle(
                new DeleteTenantCommand(TenantA.ToString(), CascadeChildren: true),
                CancellationToken.None
            );

        // Asserting the absence of THIS refusal rather than overall success: past the gate the
        // handler runs on substitute repositories and may well fail further down, which is fine
        // and is not what this test is about.
        result.Error?.Message.Should().NotBe("tenant.cascadeDeletePermissionRequired");
    }

    [Fact]
    public async Task CascadeDeleteTenant_ShouldRefuse_ForACallerHoldingTheNonCascadeDeletePermissionOnly()
    {
        // Guards against the "grant the permission and never test denial" shape from the other
        // side: it shows that holding the adjacent, similarly-named permission is not enough.
        // A gate accidentally rewritten to check "tenants.delete" would pass the test above and
        // fail this one.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.delete", "tenants.create", "tenants.update", "tenants.view");

        var result = await BuildDeleteTenantHandler(caller, TenantWithOneChild())
            .Handle(
                new DeleteTenantCommand(TenantA.ToString(), CascadeChildren: true),
                CancellationToken.None
            );

        result.Error.Message.Should().Be("tenant.cascadeDeletePermissionRequired");
    }

    // ── Device revocation ───────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(RevokeDeviceCommandHandler),
        "a device may only be revoked by its owner, or by the system protected admin"
    )]
    public async Task RevokeDevice_ShouldRefuse_WhenTheDeviceBelongsToAnotherAdmin()
    {
        var deviceId = Guid.NewGuid();
        var devices = Substitute.For<IDeviceRegistrationRepository>();
        devices
            .GetByIdAsync(deviceId, Arg.Any<CancellationToken>())
            .Returns(new DeviceRegistration { Id = deviceId, AdminId = OtherAdminId });

        // Deliberately over-endowed except in the one dimension that matters: this caller holds
        // every identity-context permission there is and is a Super Admin. Neither buys access to
        // a device it does not own, because the gate is ownership plus the system protected admin.
        var caller = FakeCurrentUser
            .SuperAdmin()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("identity-context.view", "identity-context.revoke_device");

        var result = await BuildRevokeDeviceHandler(caller, devices)
            .Handle(new RevokeDeviceCommand(deviceId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();

        // ErrorType, not Error.Code. This handler returns the legacy parameterless
        // Error.Forbidden(), whose code is the literal "Error.Forbidden" rather than
        // ErrorCodes.Forbidden and whose message is a hard-coded English string instead of a
        // localization key -- unlike every other refusal in this file. Asserting the type pins the
        // semantics that matter here; asserting the code would pin an inconsistency this test has
        // no business freezing.
        result.Error.Type.Should().Be(ErrorType.Forbidden);

        // And nothing was written. A refusal that still mutated the row would be a worse bug than
        // no refusal at all, and the status code alone cannot see it.
        devices.DidNotReceive().Update(Arg.Any<DeviceRegistration>());
    }

    [Fact]
    public async Task RevokeDevice_ShouldSucceed_ForTheDevicesOwnAdmin()
    {
        // Positive control: identical call, only the owner differs.
        var deviceId = Guid.NewGuid();
        var devices = Substitute.For<IDeviceRegistrationRepository>();
        var device = new DeviceRegistration { Id = deviceId, AdminId = CallerId };
        devices.GetByIdAsync(deviceId, Arg.Any<CancellationToken>()).Returns(device);

        // Note this caller holds NO permissions and no role at all: ownership is the authority.
        var owner = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);

        var result = await BuildRevokeDeviceHandler(owner, devices)
            .Handle(new RevokeDeviceCommand(deviceId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        device.IsRevoked.Should().BeTrue();
    }

    [Fact]
    public async Task RevokeDevice_ShouldSucceed_ForTheSystemProtectedAdminOnAnothersDevice()
    {
        // The second half of the gate's disjunction. Without this, a gate rewritten to check only
        // ownership would still pass every other test in this section.
        var deviceId = Guid.NewGuid();
        var devices = Substitute.For<IDeviceRegistrationRepository>();
        var device = new DeviceRegistration { Id = deviceId, AdminId = OtherAdminId };
        devices.GetByIdAsync(deviceId, Arg.Any<CancellationToken>()).Returns(device);

        var systemAdmin = FakeCurrentUser.SystemProtectedAdmin().WithId(CallerId);

        var result = await BuildRevokeDeviceHandler(systemAdmin, devices)
            .Handle(new RevokeDeviceCommand(deviceId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        device.IsRevoked.Should().BeTrue();
    }

    // ── Menu overrides, per scope ───────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(SaveMenuOverrideCommandHandler),
        "menus.customize_tenant gates a tenant-wide menu override; menus.customize only covers a personal one"
    )]
    public async Task SaveTenantMenuOverride_ShouldRefuse_WhenCallerHoldsOnlyThePersonalScopePermission()
    {
        // The exact confusion a permissive caller hides: two similarly-named permissions guarding
        // two different blast radii. This caller may customize its own menu and is asking to
        // rewrite the menu for the whole tenant.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.customize");

        var result = await BuildSaveMenuOverrideHandler(caller)
            .Handle(
                new SaveMenuOverrideCommand(
                    MenuItemId: Guid.NewGuid(),
                    Scope: MenuOverrideScope.Tenant,
                    NameEnOverride: "Renamed",
                    NameArOverride: null,
                    OrderOverride: null,
                    ParentMenuItemIdOverride: null,
                    IsHidden: false
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("menu.permissionRequired");
    }

    [Fact]
    public async Task SavePersonalMenuOverride_ShouldReachPastTheGate_WithThePersonalScopePermission()
    {
        // Same caller, same permission, same handler -- only the scope changes. Together with the
        // test above this pins the gate to the scope rather than to the permission's mere presence.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.customize");

        var result = await BuildSaveMenuOverrideHandler(caller)
            .Handle(
                new SaveMenuOverrideCommand(
                    MenuItemId: Guid.NewGuid(),
                    Scope: MenuOverrideScope.User,
                    NameEnOverride: "Renamed",
                    NameArOverride: null,
                    OrderOverride: null,
                    ParentMenuItemIdOverride: null,
                    IsHidden: false
                ),
                CancellationToken.None
            );

        result.Error?.Message.Should().NotBe("menu.permissionRequired");
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteMenuOverrideCommandHandler),
        "a personal menu override may only be deleted by the admin it belongs to"
    )]
    public async Task DeleteMenuOverride_ShouldRefuse_ForAnotherAdminsPersonalOverride()
    {
        var overrideId = Guid.NewGuid();
        var overrides = Substitute.For<ITenantMenuOverrideRepository>();
        overrides
            .GetByIdAsync(overrideId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMenuOverride
                {
                    Id = overrideId,
                    Scope = MenuOverrideScope.User,
                    AdminId = OtherAdminId,
                    TenantId = TenantA,
                }
            );

        // Holds the permission the scope requires. The refusal must come from ownership.
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.customize", "menus.customize_tenant");

        var result = await BuildDeleteMenuOverrideHandler(caller, overrides)
            .Handle(new DeleteMenuOverrideCommand(overrideId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // This handler has three distinct Forbidden returns. The key is the only thing that says
        // which one fired, and therefore the only thing that says the ownership check exists.
        result.Error.Message.Should().Be("menu.deleteOwnOverrides");
        overrides.DidNotReceive().Delete(Arg.Any<TenantMenuOverride>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteMenuOverrideCommandHandler),
        "a tenant-scoped menu override may only be deleted from within its own tenant"
    )]
    public async Task DeleteMenuOverride_ShouldRefuse_ForAnotherTenantsTenantScopedOverride()
    {
        var overrideId = Guid.NewGuid();
        var overrides = Substitute.For<ITenantMenuOverrideRepository>();
        overrides
            .GetByIdAsync(overrideId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMenuOverride
                {
                    Id = overrideId,
                    Scope = MenuOverrideScope.Tenant,
                    TenantId = TenantB,
                }
            );

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.customize", "menus.customize_tenant");

        var result = await BuildDeleteMenuOverrideHandler(caller, overrides)
            .Handle(new DeleteMenuOverrideCommand(overrideId), CancellationToken.None);

        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("menu.deleteOwnTenantOverrides");
        overrides.DidNotReceive().Delete(Arg.Any<TenantMenuOverride>());
    }

    [Fact]
    public async Task DeleteMenuOverride_ShouldSucceed_ForTheCallersOwnTenantScopedOverride()
    {
        // Positive control for both menu-delete refusals above: the same caller, permission and
        // scope, differing only in whose tenant the row belongs to.
        var overrideId = Guid.NewGuid();
        var row = new TenantMenuOverride
        {
            Id = overrideId,
            Scope = MenuOverrideScope.Tenant,
            TenantId = TenantA,
        };
        var overrides = Substitute.For<ITenantMenuOverrideRepository>();
        overrides.GetByIdAsync(overrideId, Arg.Any<CancellationToken>()).Returns(row);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.customize_tenant");

        var result = await BuildDeleteMenuOverrideHandler(caller, overrides)
            .Handle(new DeleteMenuOverrideCommand(overrideId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        overrides.Received(1).Delete(row);
    }

    // ── Handler construction ────────────────────────────────────────────────────
    //
    // Substitutes throughout, except for the localizer and the id encryption, which are the
    // passthrough doubles this folder already shares. The gate under test is always reached before
    // any write, so on the refusal path nothing downstream is touched; on the positive-control path
    // the substitutes return their defaults and the handler stops at its next check, which is why
    // those assertions read the absence of a specific refusal rather than overall success.

    /// <summary>
    /// A tenant carrying exactly one child, which is the precondition that makes
    /// <c>DeleteTenantCommandHandler</c> reach its cascade gates at all.
    /// </summary>
    private static Tenant TenantWithOneChild() =>
        new()
        {
            Id = TenantA,
            HierarchyPath = $"/{TenantA}/",
            ChildTenants = [new Tenant { Id = Guid.NewGuid() }],
        };

    private DeleteTenantCommandHandler BuildDeleteTenantHandler(ICurrentUser caller, Tenant tenant)
    {
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(tenant.Id, Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(tenant);
        tenants
            .GetDescendantIdsAsync(tenant.Id, Arg.Any<CancellationToken>())
            .Returns([.. tenant.ChildTenants.Select(c => c.Id)]);

        var dataScope = Substitute.For<IDataScopeService>();
        // Null means "all tenants" in this service's contract, so the data-scope check upstream of
        // the gates is a pass. Leaving it as the substitute default (null task result) would refuse
        // for the wrong reason and make the refusal tests below meaningless.
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var features = Substitute.For<IFeatureChecker>();
        // The plan feature gate sits immediately BEFORE the permission gate and returns the same
        // error code. Enabling it here is what forces the permission gate to be the refusal the
        // tests observe.
        features
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        return new DeleteTenantCommandHandler(
            tenants,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<ICustomerAccountRepository>(),
            _enc,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            Substitute.For<IAuditService>(),
            caller,
            Substitute.For<IAdminPermissionCache>(),
            features,
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<ITenantDomainRepository>(),
            _l
        );
    }

    private RevokeDeviceCommandHandler BuildRevokeDeviceHandler(
        ICurrentUser caller,
        IDeviceRegistrationRepository devices
    ) =>
        new(
            devices,
            Substitute.For<IIdentityUnitOfWork>(),
            caller,
            _enc,
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            _l
        );

    private SaveMenuOverrideCommandHandler BuildSaveMenuOverrideHandler(ICurrentUser caller)
    {
        var menuItems = Substitute.For<IMenuItemRepository>();
        // The handler resolves the menu item before it checks authority, so an unfound item would
        // short-circuit to NotFound and the gate would never be reached.
        menuItems
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new MenuItem { Id = callInfo.Arg<Guid>() });
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(ci.Arg<CancellationToken>())
            );

        return new SaveMenuOverrideCommandHandler(
            Substitute.For<ITenantMenuOverrideRepository>(),
            menuItems,
            caller,
            uow,
            _l
        );
    }

    private DeleteMenuOverrideCommandHandler BuildDeleteMenuOverrideHandler(
        ICurrentUser caller,
        ITenantMenuOverrideRepository overrides
    )
    {
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );

        return new(overrides, caller, uow, _l);
    }

    // ── Workspace enumeration ──────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetAllWorkspacesQueryHandler),
        "menus.view (or SuperAdmin) gates GetAllWorkspacesQueryHandler against unprivileged callers"
    )]
    public async Task GetAllWorkspaces_ShouldRefuse_WhenCallerLacksMenusViewPermission()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);

        var workspaces = Substitute.For<IWorkspaceRepository>();
        var menuItems = Substitute.For<IMenuItemRepository>();
        var handler = new GetAllWorkspacesQueryHandler(workspaces, menuItems, caller, _enc, _l);

        var result = await handler.Handle(
            new GetAllWorkspacesQuery(IncludeDisabled: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("auth.forbidden");
        await workspaces.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAllWorkspaces_ShouldExcludeDisabledWorkspaces_WhenRegularAdminWithMenusViewPassesIncludeDisabled()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("menus.view");

        var workspaces = Substitute.For<IWorkspaceRepository>();
        workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns(new List<Workspace>());
        var menuItems = Substitute.For<IMenuItemRepository>();
        menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns(new List<MenuItem>());

        var handler = new GetAllWorkspacesQueryHandler(workspaces, menuItems, caller, _enc, _l);

        var result = await handler.Handle(
            new GetAllWorkspacesQuery(IncludeDisabled: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await workspaces.Received(1).GetAllEnabledAsync(Arg.Any<CancellationToken>());
        await workspaces.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
        await menuItems.Received(1).GetAllActiveAsync(Arg.Any<CancellationToken>());
        await menuItems.DidNotReceive().GetAllIncludingInactiveAsync(Arg.Any<CancellationToken>());
    }

    // ── Switchable tenant discovery ────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetSwitchableTenantsQueryHandler),
        "tenants.drill_down gates GetSwitchableTenantsQueryHandler against unprivileged callers"
    )]
    public async Task GetSwitchableTenants_ShouldRefuse_WhenCallerLacksDrillDownPermission()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);

        var tenants = Substitute.For<ITenantRepository>();
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var handler = new GetSwitchableTenantsQueryHandler(
            tenants,
            hierarchy,
            grants,
            _enc,
            caller,
            _l
        );

        var result = await handler.Handle(
            new GetSwitchableTenantsQuery(null, 1, 50),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        result.Error.Message.Should().Be("auth.forbidden");
        await tenants
            .DidNotReceiveWithAnyArgs()
            .GetSwitchablePagedAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task GetSwitchableTenants_ShouldReturnEmptyPage_WhenProtectedAdminHasNoActiveGrants()
    {
        var caller = FakeCurrentUser.SystemProtectedAdmin().WithId(CallerId);

        var tenants = Substitute.For<ITenantRepository>();
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        grants
            .GetActiveTenantContextTargetIdsAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        var handler = new GetSwitchableTenantsQueryHandler(
            tenants,
            hierarchy,
            grants,
            _enc,
            caller,
            _l
        );

        var result = await handler.Handle(
            new GetSwitchableTenantsQuery(null, 1, 50),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
    }

    // ── Tenant settings self-edit quota/audit refusal ─────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateTenantSettingsCommandHandler),
        "tenants.update and platform ownership guard refuse unauthorized callers and tenant self-edits of quota/audit settings"
    )]
    public async Task UpdateTenantSettings_ShouldRefuse_WhenTenantSelfEditsPlatformOwnedQuotaOrAuditFields()
    {
        var tenant = new Tenant
        {
            Id = TenantA,
            Code = "ORG_A",
            Name = "Org A",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = TenantA,
                MaxAdmins = 5,
                AuditEnabled = true,
                AuditRetentionDays = 90,
            },
        };
        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetByIdWithSettingsAsync(TenantA, Arg.Any<CancellationToken>()).Returns(tenant);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)[TenantA]);
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // 1. Missing tenants.update refuses before loading the tenant.
        var noPermCaller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var noPermHandler = new UpdateTenantSettingsCommandHandler(
            tenants,
            _enc,
            dataScope,
            uow,
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            noPermCaller,
            _l
        );
        var noPermResult = await noPermHandler.Handle(
            new UpdateTenantSettingsCommand(_enc.Encrypt(TenantA), CompanyName: "X"),
            CancellationToken.None
        );
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenants.DidNotReceiveWithAnyArgs().GetByIdWithSettingsAsync(default, default);

        // 2. Tenant caller WITH tenants.update cannot self-raise quotas or disable audit.
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.update");
        var handler = new UpdateTenantSettingsCommandHandler(
            tenants,
            _enc,
            dataScope,
            uow,
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            tenantCaller,
            _l
        );

        var result = await handler.Handle(
            new UpdateTenantSettingsCommand(_enc.Encrypt(TenantA), MaxAdmins: 999),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenantSettings_ShouldSucceed_WhenPlatformAdminChangesQuotas()
    {
        var tenant = new Tenant
        {
            Id = TenantA,
            Code = "ORG_A",
            Name = "Org A",
            IsActive = true,
            Settings = new TenantSettings
            {
                TenantId = TenantA,
                MaxAdmins = 5,
                AuditEnabled = true,
                AuditRetentionDays = 90,
            },
        };
        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetByIdWithSettingsAsync(TenantA, Arg.Any<CancellationToken>()).Returns(tenant);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var platformCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .WithPermissions("tenants.update");

        var handler = new UpdateTenantSettingsCommandHandler(
            tenants,
            _enc,
            dataScope,
            uow,
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            platformCaller,
            _l
        );

        var result = await handler.Handle(
            new UpdateTenantSettingsCommand(_enc.Encrypt(TenantA), MaxAdmins: 999),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        tenant.Settings.MaxAdmins.Should().Be(999);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Tenant update permission, tenant access & internal deactivation refusal ───

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateTenantCommandHandler),
        "tenants.update and CanAccessTenant gate tenant updates and refuse deactivating internal workspaces"
    )]
    public async Task UpdateTenant_ShouldRefuse_WhenUnauthorizedOrDeactivatingInternalTenant()
    {
        var internalTenantId = Guid.NewGuid();
        var internalTenant = new Tenant
        {
            Id = internalTenantId,
            Code = InternalTenantConstants.ScripeTenantCode,
            Name = InternalTenantConstants.ScripeTenantName,
            Kind = TenantKind.Internal,
            IsActive = true,
        };
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(internalTenantId, Arg.Any<CancellationToken>())
            .Returns(internalTenant);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var permissionCache = Substitute.For<IAdminPermissionCache>();

        // 1. Missing tenants.update permission refuses before loading tenant.
        var noPermCaller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var noPermResult = await new UpdateTenantCommandHandler(
            tenants,
            _enc,
            uow,
            dataScope,
            permissionCache,
            noPermCaller,
            _l
        ).Handle(
            new UpdateTenantCommand(_enc.Encrypt(TenantA), "Org A", null, null, true),
            CancellationToken.None
        );
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.NotFound);

        // 2. Cross-tenant caller holding tenants.update for TenantA cannot update TenantB.
        var crossTenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.update");
        var crossTenantResult = await new UpdateTenantCommandHandler(
            tenants,
            _enc,
            uow,
            dataScope,
            permissionCache,
            crossTenantCaller,
            _l
        ).Handle(
            new UpdateTenantCommand(_enc.Encrypt(TenantB), "Org B", null, null, true),
            CancellationToken.None
        );
        crossTenantResult.IsSuccess.Should().BeFalse();
        crossTenantResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenants.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);

        // 3. Even a system protected caller with tenants.update cannot deactivate an internal tenant.
        var protectedCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .WithPermissions("tenants.update");
        var internalDeactivateResult = await new UpdateTenantCommandHandler(
            tenants,
            _enc,
            uow,
            dataScope,
            permissionCache,
            protectedCaller,
            _l
        ).Handle(
            new UpdateTenantCommand(_enc.Encrypt(internalTenantId), "SCRIPE", null, null, false),
            CancellationToken.None
        );
        internalDeactivateResult.IsSuccess.Should().BeFalse();
        internalDeactivateResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        internalDeactivateResult.Error.Message.Should().Be("tenant.internalDeactivateForbidden");
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTenant_ShouldReachPastGate_WithPermissionAndTenantAccess()
    {
        var tenant = new Tenant
        {
            Id = TenantA,
            Code = "ORG_A",
            Name = "Org A",
            Kind = TenantKind.Customer,
            IsActive = true,
        };
        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetByIdAsync(TenantA, Arg.Any<CancellationToken>()).Returns(tenant);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)[TenantA]);
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.update");

        var result = await new UpdateTenantCommandHandler(
            tenants,
            _enc,
            uow,
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            caller,
            _l
        ).Handle(
            new UpdateTenantCommand(_enc.Encrypt(TenantA), "Org A Updated", null, null, true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        tenant.Name.Should().Be("Org A Updated");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GrantScopedAccess_ShouldRefuse_WhenNonProtectedCallerGrantsSelfOrAllTenants()
    {
        var permissions = Substitute.For<IPermissionRepository>();
        permissions
            .GetByCodeAsync("leads", "view", Arg.Any<CancellationToken>())
            .Returns(
                new Permission
                {
                    Id = Guid.NewGuid(),
                    Resource = "leads",
                    Action = "view",
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("identity_context.scopes_manage", "leads.view");

        var handler = new GrantScopedAccessCommandHandler(
            Substitute.For<IScopeGrantRepository>(),
            permissions,
            uow,
            caller,
            _enc,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IPublisher>(),
            _l
        );

        var selfGrantResult = await handler.Handle(
            new GrantScopedAccessCommand(
                _enc.Encrypt(CallerId),
                "leads",
                "view",
                "own_tenant",
                "Self grant check",
                null
            ),
            CancellationToken.None
        );

        selfGrantResult.IsSuccess.Should().BeFalse();
        selfGrantResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        selfGrantResult.Error.Message.Should().Be("identityContext.cannotGrantToSelf");

        var allTenantsResult = await handler.Handle(
            new GrantScopedAccessCommand(
                _enc.Encrypt(OtherAdminId),
                "leads",
                "view",
                "all_tenants",
                "Cross-tenant grant escalation check",
                null
            ),
            CancellationToken.None
        );

        allTenantsResult.IsSuccess.Should().BeFalse();
        allTenantsResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Split Security Policy & Customization Containment Refusals (SCRIPE-805) ──

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateCurrentTenantSecurityPolicyCommandHandler),
        "tenant_security_policy.update and active tenant context gate current-tenant security policy updates"
    )]
    public async Task UpdateCurrentTenantSecurityPolicy_ShouldRefuse_WhenPermissionOrTenantMissing()
    {
        var tenants = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // 1. Caller holding only tenant_settings.update (without tenant_security_policy.update) is refused
        var brandingOnlyCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenant_settings.update");
        var missingPermResult = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenants,
            brandingOnlyCaller,
            uow,
            _l
        ).Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(Require2FA: false),
            CancellationToken.None
        );
        missingPermResult.IsSuccess.Should().BeFalse();
        missingPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // 2. Tenantless caller is refused
        var tenantlessCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("tenant_security_policy.update");
        var tenantlessResult = await new UpdateCurrentTenantSecurityPolicyCommandHandler(
            tenants,
            tenantlessCaller,
            uow,
            _l
        ).Handle(
            new UpdateCurrentTenantSecurityPolicyCommand(PasswordMinLength: 8),
            CancellationToken.None
        );
        tenantlessResult.IsSuccess.Should().BeFalse();
        tenantlessResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateTenantSecurityPolicyCommandHandler),
        "tenant_security_policy.update, CanAccessTenant, and DataScopeService gate targeted tenant security policy updates"
    )]
    public async Task UpdateTenantSecurityPolicy_ShouldRefuse_WhenUnauthorizedOrCrossTenant()
    {
        var tenants = Substitute.For<ITenantRepository>();
        var tenantBSettings = new TenantSettings { TenantId = TenantB };
        tenantBSettings.AdvanceRowVersion();
        tenants
            .GetByIdWithSettingsAsync(TenantB, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = TenantB,
                    Code = "ORG_B",
                    Name = "Org B",
                    IsActive = true,
                    Settings = tenantBSettings,
                }
            );
        var dataScope = Substitute.For<IDataScopeService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // 1. Cross-tenant caller whose CanAccessTenant(TenantB) == false (even if DataScope lists TenantB)
        // refuses BEFORE loading target TenantB settings.
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([TenantB]);
        var crossTenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenant_security_policy.update");
        var crossResult = await new UpdateTenantSecurityPolicyCommandHandler(
            tenants,
            dataScope,
            uow,
            crossTenantCaller,
            _l
        ).Handle(
            new UpdateTenantSecurityPolicyCommand(TenantB, Require2FA: false),
            CancellationToken.None
        );
        crossResult.IsSuccess.Should().BeFalse();
        crossResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenants
            .DidNotReceive()
            .GetByIdWithSettingsAsync(TenantB, Arg.Any<CancellationToken>());

        // 2. Scope-denied caller (CanAccessTenant == true but DataScope omits target) refuses BEFORE loading target.
        dataScope
            .GetAccessibleTenantIdsAsync(
                "tenant_security_policy.update",
                Arg.Any<CancellationToken>()
            )
            .Returns([TenantA]);
        var scopedCaller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .WithPermissions("tenant_security_policy.update");
        var scopeDeniedResult = await new UpdateTenantSecurityPolicyCommandHandler(
            tenants,
            dataScope,
            uow,
            scopedCaller,
            _l
        ).Handle(
            new UpdateTenantSecurityPolicyCommand(TenantB, Require2FA: false),
            CancellationToken.None
        );
        scopeDeniedResult.IsSuccess.Should().BeFalse();
        scopeDeniedResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await tenants
            .DidNotReceive()
            .GetByIdWithSettingsAsync(TenantB, Arg.Any<CancellationToken>());

        // 3. Missing permission on own tenant refuses with 403 Forbidden
        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenants.update", "tenant_settings.update");
        var noPermResult = await new UpdateTenantSecurityPolicyCommandHandler(
            tenants,
            dataScope,
            uow,
            noPermCaller,
            _l
        ).Handle(
            new UpdateTenantSecurityPolicyCommand(TenantA, PasswordMinLength: 10),
            CancellationToken.None
        );
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ApplyDashboardPresetCommandHandler),
        "system_settings.update / IsSystemProtectedAdmin gates platform default preset application and tenant_settings.update / tenant visibility gates tenant preset application"
    )]
    public async Task ApplyDashboardPreset_ShouldRefuse_UnauthorizedSystemOrTenantCallers()
    {
        var tenantAPresetId = Guid.NewGuid();
        var tenantAPreset = new DashboardPreset
        {
            Id = tenantAPresetId,
            Name = "Owned",
            Slug = "owned",
            ThemeDataJson = """{"colorTheme":"blue"}""",
            IsSystem = false,
            TenantId = TenantA,
        };
        var presetId = Guid.NewGuid();
        var preset = new DashboardPreset
        {
            Id = presetId,
            Name = "Other",
            Slug = "other",
            ThemeDataJson = """{"colorTheme":"blue"}""",
            IsSystem = false,
            TenantId = TenantB,
        };
        var customizationRepo = Substitute.For<ICustomizationRepository>();
        customizationRepo
            .GetDashboardPresetByIdAsync(tenantAPresetId, Arg.Any<CancellationToken>())
            .Returns(tenantAPreset);
        customizationRepo
            .GetDashboardPresetByIdAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(preset);
        var tenants = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        // 1. Non-protected platform caller without system_settings.update is refused
        var nonProtected = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("system_settings.update");
        var sysResult = await new ApplyDashboardPresetCommandHandler(
            customizationRepo,
            tenants,
            _enc,
            uow,
            nonProtected,
            _l
        ).Handle(new ApplyDashboardPresetCommand(_enc.Encrypt(presetId)), CancellationToken.None);
        sysResult.IsSuccess.Should().BeFalse();
        sysResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // 2. Tenant caller without tenant_settings.update is refused even on its own TenantA preset
        var noPermTenant = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var noPermResult = await new ApplyDashboardPresetCommandHandler(
            customizationRepo,
            tenants,
            _enc,
            uow,
            noPermTenant,
            _l
        ).Handle(
            new ApplyDashboardPresetCommand(_enc.Encrypt(tenantAPresetId)),
            CancellationToken.None
        );
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // 3. TenantA caller with tenant_settings.update cannot apply TenantB private preset
        var tenantACaller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenant_settings.update");
        var crossPresetResult = await new ApplyDashboardPresetCommandHandler(
            customizationRepo,
            tenants,
            _enc,
            uow,
            tenantACaller,
            _l
        ).Handle(new ApplyDashboardPresetCommand(_enc.Encrypt(presetId)), CancellationToken.None);
        crossPresetResult.IsSuccess.Should().BeFalse();
        crossPresetResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(SaveDashboardPresetCommandHandler),
        "tenant_settings.update and system_settings.update gate saving dashboard presets"
    )]
    public async Task SaveDashboardPreset_ShouldRefuse_WithoutSettingsUpdatePermission()
    {
        var customizationRepo = Substitute.For<ICustomizationRepository>();
        var tenants = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var tenantNoPerm = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var tenantRes = await new SaveDashboardPresetCommandHandler(
            customizationRepo,
            tenants,
            _enc,
            uow,
            tenantNoPerm,
            _l
        ).Handle(new SaveDashboardPresetCommand("NoPerm"), CancellationToken.None);
        tenantRes.IsSuccess.Should().BeFalse();
        tenantRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var platformNoProtected = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("system_settings.update");
        var platformRes = await new SaveDashboardPresetCommandHandler(
            customizationRepo,
            tenants,
            _enc,
            uow,
            platformNoProtected,
            _l
        ).Handle(new SaveDashboardPresetCommand("NoPerm"), CancellationToken.None);
        platformRes.IsSuccess.Should().BeFalse();
        platformRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteDashboardPresetCommandHandler),
        "tenant_settings.update, system_settings.update, and preset tenant ownership gate deleting dashboard presets"
    )]
    public async Task DeleteDashboardPreset_ShouldRefuse_WithoutPermissionOrOwnership()
    {
        var tenantAPresetId = Guid.NewGuid();
        var presetId = Guid.NewGuid();
        var customizationRepo = Substitute.For<ICustomizationRepository>();
        customizationRepo
            .GetDashboardPresetByIdAsync(tenantAPresetId, Arg.Any<CancellationToken>())
            .Returns(
                new DashboardPreset
                {
                    Id = tenantAPresetId,
                    Name = "Mine",
                    Slug = "mine",
                    ThemeDataJson = """{"colorTheme":"blue"}""",
                    IsSystem = false,
                    TenantId = TenantA,
                }
            );
        customizationRepo
            .GetDashboardPresetByIdAsync(presetId, Arg.Any<CancellationToken>())
            .Returns(
                new DashboardPreset
                {
                    Id = presetId,
                    Name = "Theirs",
                    Slug = "theirs",
                    ThemeDataJson = """{"colorTheme":"blue"}""",
                    IsSystem = false,
                    TenantId = TenantB,
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var noPerm = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var noPermRes = await new DeleteDashboardPresetCommandHandler(
            customizationRepo,
            _enc,
            uow,
            noPerm,
            _l
        ).Handle(
            new DeleteDashboardPresetCommand(_enc.Encrypt(tenantAPresetId)),
            CancellationToken.None
        );
        noPermRes.IsSuccess.Should().BeFalse();
        noPermRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var crossTenant = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("tenant_settings.update");
        var crossRes = await new DeleteDashboardPresetCommandHandler(
            customizationRepo,
            _enc,
            uow,
            crossTenant,
            _l
        ).Handle(new DeleteDashboardPresetCommand(_enc.Encrypt(presetId)), CancellationToken.None);
        crossRes.IsSuccess.Should().BeFalse();
        crossRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDashboardPresetsQueryHandler),
        "tenant_settings.view or system_settings.view gates dashboard preset listing"
    )]
    public async Task GetDashboardPresets_ShouldRefuse_UnauthorizedTenantOrPlatformCallers()
    {
        var customizationRepo = Substitute.For<ICustomizationRepository>();

        var tenantNoPerm = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.view");
        var tenantRes = await new GetDashboardPresetsQueryHandler(
            customizationRepo,
            _enc,
            tenantNoPerm,
            _l
        ).Handle(new GetDashboardPresetsQuery(), CancellationToken.None);
        tenantRes.IsSuccess.Should().BeFalse();
        tenantRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var platformNoPerm = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .WithPermissions("system_settings.view");

        var protectedNoPerm = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithId(CallerId)
            .WithPermissions("tenant_settings.view");
        var platformRes = await new GetDashboardPresetsQueryHandler(
            customizationRepo,
            _enc,
            platformNoPerm,
            _l
        ).Handle(new GetDashboardPresetsQuery(), CancellationToken.None);
        platformRes.IsSuccess.Should().BeFalse();
        platformRes.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var protectedRes = await new GetDashboardPresetsQueryHandler(
            customizationRepo,
            _enc,
            protectedNoPerm,
            _l
        ).Handle(new GetDashboardPresetsQuery(), CancellationToken.None);
        protectedRes.IsSuccess.Should().BeFalse();
        protectedRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await customizationRepo
            .DidNotReceive()
            .GetDashboardPresetsAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCurrentAdminSettings_ShouldRefuse_WhenImpersonatingOrOverrideLocked()
    {
        var admin = new Admin
        {
            Id = CallerId,
            TenantId = TenantA,
            Email = "admin@tenant-a.test",
            Username = "admin_a",
            PasswordHash = "hash",
        };
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(admin);
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = TenantA,
                    Code = "TA",
                    Name = "Tenant A",
                    Settings = new TenantSettings
                    {
                        TenantId = TenantA,
                        AllowAdminThemeOverride = true,
                    },
                }
            );
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var impersonating = Substitute.For<ICurrentUser>();
        impersonating.IsImpersonating.Returns(true);
        impersonating.Id.Returns(CallerId);
        impersonating.EffectiveTenantId.Returns(TenantA);
        var impRes = await new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            impersonating,
            _l,
            tenantRepo
        ).Handle(
            new UpdateCurrentAdminSettingsCommand("""{"colorTheme":"emerald"}"""),
            CancellationToken.None
        );
        impRes.IsSuccess.Should().BeFalse();
        impRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        impRes.Error.Message.Should().Be(_l["auth.impersonationWriteForbidden"]);

        tenantRepo
            .GetByIdWithSettingsReadOnlyAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = TenantA,
                    Code = "TA",
                    Name = "Tenant A",
                    Settings = new TenantSettings
                    {
                        TenantId = TenantA,
                        AllowAdminThemeOverride = false,
                    },
                }
            );
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var lockedRes = await new UpdateCurrentAdminSettingsCommandHandler(
            adminRepo,
            uow,
            caller,
            _l,
            tenantRepo
        ).Handle(
            new UpdateCurrentAdminSettingsCommand("""{"colorTheme":"emerald"}"""),
            CancellationToken.None
        );
        lockedRes.IsSuccess.Should().BeFalse();
        lockedRes.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
