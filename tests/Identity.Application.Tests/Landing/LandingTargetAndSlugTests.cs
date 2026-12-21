using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Identity.Application.Mapping;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// TDD verification for Task 4: structured landing targets, slug immutability/cascade,
/// retired target migration, Role CRUD validation, clone permission pruning, and AstraFlow mappers.
/// </summary>
public sealed class LandingTargetAndSlugTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.ArgAt<string>(0)} not found");
        l.AlreadyExists(Arg.Any<string>()).Returns(ci => $"{ci.ArgAt<string>(0)} already exists");
        l.Entity(Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(0));
        return l;
    }

    [Theory]
    [InlineData("default", LandingTargetKind.Default, null, "default")]
    [InlineData("overview", LandingTargetKind.Overview, null, "overview")]
    [InlineData("hub", LandingTargetKind.Hub, null, "hub")]
    [InlineData("workspace:crm", LandingTargetKind.Workspace, "crm", "workspace:crm")]
    [InlineData("menu:crm-leads", LandingTargetKind.MenuItem, "crm-leads", "menu:crm-leads")]
    [InlineData(
        "menu:user_groups_1",
        LandingTargetKind.MenuItem,
        "user_groups_1",
        "menu:user_groups_1"
    )]
    [InlineData("  Workspace:CRM  ", LandingTargetKind.Workspace, "crm", "workspace:crm")]
    public void LandingTargetParser_AcceptsValidStructuredTokens(
        string raw,
        LandingTargetKind expectedKind,
        string? expectedKey,
        string expectedNormalized
    )
    {
        var ok = LandingTargetParser.TryParse(raw, out var parsed);

        ok.Should().BeTrue();
        parsed.Kind.Should().Be(expectedKind);
        parsed.Key.Should().Be(expectedKey);
        parsed.NormalizedToken.Should().Be(expectedNormalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("route:/crm")]
    [InlineData("/overview")]
    [InlineData("//evil.com")]
    [InlineData("https://evil.com")]
    [InlineData("workspace:")]
    [InlineData("menu:")]
    [InlineData("workspace:-crm")]
    [InlineData("menu:crm/leads")]
    [InlineData("menu:crm-اختبار")]
    [InlineData("hub\u00e9")]
    [InlineData("hub\n")]
    public void LandingTargetParser_RejectsInvalidOrRawRoutes(string? raw)
    {
        var ok = LandingTargetParser.TryParse(raw, out _);
        ok.Should().BeFalse();
    }

    [Fact]
    public void LandingTargetParser_RejectsStringsExceeding128Chars()
    {
        var tooLong = "menu:" + new string('a', 124); // 129 chars
        tooLong.Length.Should().Be(129);

        LandingTargetParser.TryParse(tooLong, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    [InlineData("hub")]
    public async Task LandingTargetValidator_RejectsEnforcementOnNonSpecificTargets(string? target)
    {
        var validator = new LandingTargetValidator(
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IWorkspaceRepository>(),
            CreateLocalizer()
        );

        var result = await validator.ValidateForRoleAsync(
            target,
            isLandingEnforced: true,
            roleTenantId: Guid.NewGuid(),
            rolePermissionCodes: null,
            isSystemRole: false,
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task LandingTargetValidator_RejectsPlatformOnlyWorkspaceAndMenuOnTenantRole()
    {
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var tenantId = Guid.NewGuid();

        wsRepo
            .GetByKeyAsync("platform-ops", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = "platform-ops",
                    NameEn = "Platform Ops",
                    NameAr = "Platform Ops",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.PlatformOnly,
                }
            );
        menuRepo
            .GetBySlugAsync("tenants", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "tenants",
                    NameEn = "Tenants",
                    NameAr = "Tenants",
                    Href = "/tenants",
                    IsActive = true,
                    RequiresPlatformContext = true,
                }
            );

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());

        var wsResult = await validator.ValidateForRoleAsync(
            "workspace:platform-ops",
            false,
            tenantId,
            null,
            false,
            CancellationToken.None
        );
        var menuResult = await validator.ValidateForRoleAsync(
            "menu:tenants",
            false,
            tenantId,
            null,
            false,
            CancellationToken.None
        );

        wsResult.IsFailure.Should().BeTrue();
        wsResult.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        menuResult.IsFailure.Should().BeTrue();
        menuResult.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.com")]
    [InlineData("//evil.com")]
    [InlineData("/login")]
    [InlineData("/change-password")]
    [InlineData("/activate-workspace")]
    [InlineData("/not-authorized")]
    [InlineData("/")]
    public async Task LandingTargetValidator_RejectsMenuItemWithoutValidInternalLeafHref(
        string? invalidHref
    )
    {
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetBySlugAsync("bad-leaf", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "bad-leaf",
                    NameEn = "Bad",
                    NameAr = "Bad",
                    Href = invalidHref,
                    IsActive = true,
                }
            );
        var validator = new LandingTargetValidator(
            menuRepo,
            Substitute.For<IWorkspaceRepository>(),
            CreateLocalizer()
        );

        var result = await validator.ValidateForRoleAsync(
            "menu:bad-leaf",
            false,
            Guid.NewGuid(),
            null,
            false,
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
    }

    [Fact]
    public async Task UpdateMenuItem_RejectsSlugChangeOnSystemMenuItem()
    {
        var menuId = Guid.NewGuid();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        menuRepo
            .GetByIdAsync(menuId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = menuId,
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "Leads",
                    Href = "/crm/leads",
                    IsSystem = true,
                    IsActive = true,
                }
            );

        var handler = new UpdateMenuItemCommandHandler(menuRepo, roleRepo, uow, CreateLocalizer());

        var result = await handler.Handle(
            new UpdateMenuItemCommand(
                menuId,
                "crm-leads-renamed",
                "Leads",
                "Leads",
                "/crm/leads",
                "Users",
                1,
                null,
                "crm.leads",
                null,
                "CRM.Enabled",
                true
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.MenuSystemSlugImmutable);
        await roleRepo
            .DidNotReceive()
            .UpdateLandingTargetByMenuSlugAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMenuItem_CascadesCustomSlugRenameToRoles_AndInvalidatesRolesPrefix()
    {
        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var menuRepo = new MenuItemRepository(db);
        var roleRepo = new RoleRepository(db);
        var uow = new IdentityUnitOfWork(db);

        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "old-custom",
            NameEn = "Custom",
            NameAr = "Custom",
            Href = "/custom/old",
            IsSystem = false,
            IsActive = true,
        };
        var matchingRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Ops",
            NameAr = "Ops",
            Code = "OPS",
            DefaultLandingTarget = "menu:old-custom",
            IsLandingEnforced = true,
        };
        var otherRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Other",
            NameAr = "Other",
            Code = "OTHER",
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = false,
        };
        var initialVersion = matchingRole.RowVersion!.ToArray();

        await db.MenuItems.AddAsync(menuItem);
        await db.Roles.AddRangeAsync(matchingRole, otherRole);
        await db.SaveChangesAsync();

        var cmd = new UpdateMenuItemCommand(
            menuItem.Id,
            "new-custom",
            "Custom",
            "Custom",
            "/custom/new",
            "Star",
            1,
            null,
            null,
            null,
            null,
            true
        );

        cmd.CachePrefixesToInvalidate.Should().Contain("Roles:");
        cmd.CachePrefixesToInvalidate.Should().Contain("MenuItems:");
        cmd.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");

        var handler = new UpdateMenuItemCommandHandler(menuRepo, roleRepo, uow, CreateLocalizer());
        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var updatedRole = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == matchingRole.Id);
        updatedRole.DefaultLandingTarget.Should().Be("menu:new-custom");
        updatedRole.RowVersion.Should().NotEqual(initialVersion);

        var untouchedRole = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == otherRole.Id);
        untouchedRole.DefaultLandingTarget.Should().Be("workspace:crm");
    }

    [Fact]
    public async Task MenuItemSeeder_MigrateRetiredLandingTargetsAsync_RewritesIdempotently()
    {
        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var retiredRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Sub Role",
            NameAr = "Sub Role",
            Code = "SUB",
            DefaultLandingTarget = "menu:my-subscription",
            IsLandingEnforced = true,
        };
        var initialVersion = retiredRole.RowVersion!.ToArray();
        await db.Roles.AddAsync(retiredRole);
        await db.SaveChangesAsync();

        await MenuItemSeeder.MigrateRetiredLandingTargetsAsync(
            db,
            "my-subscription",
            null,
            NullLogger.Instance,
            CancellationToken.None
        );

        var migrated = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == retiredRole.Id);
        migrated.DefaultLandingTarget.Should().BeNull();
        migrated.IsLandingEnforced.Should().BeFalse();
        migrated.RowVersion.Should().NotEqual(initialVersion);

        var versionAfterFirstRun = migrated.RowVersion!.ToArray();
        await MenuItemSeeder.MigrateRetiredLandingTargetsAsync(
            db,
            "my-subscription",
            null,
            NullLogger.Instance,
            CancellationToken.None
        );
        var afterSecond = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == retiredRole.Id);
        afterSecond.RowVersion.Should().Equal(versionAfterFirstRun);
    }

    [Fact]
    public async Task CloneRole_PreservesTargetWhenPermitted_AndResetsWhenPermissionStripped()
    {
        var tenantId = Guid.NewGuid();
        var sourceRoleId = Guid.NewGuid();
        var crmLeadsPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
        };
        var otherPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "venue.bookings",
            Action = "view",
        };
        var sourceRole = new Role
        {
            Id = sourceRoleId,
            TenantId = tenantId,
            NameEn = "CRM Rep",
            NameAr = "CRM Rep",
            Code = "CRM_REP",
            Priority = 10,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            RolePermissions =
            [
                new RolePermission
                {
                    RoleId = sourceRoleId,
                    PermissionId = crmLeadsPerm.Id,
                    Permission = crmLeadsPerm,
                },
                new RolePermission
                {
                    RoleId = sourceRoleId,
                    PermissionId = otherPerm.Id,
                    Permission = otherPerm,
                },
            ],
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(sourceRole);

        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetBySlugAsync("crm-leads", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "Leads",
                    Href = "/crm/leads",
                    Resource = "crm.leads",
                    IsActive = true,
                }
            );
        var validator = new LandingTargetValidator(
            menuRepo,
            Substitute.For<IWorkspaceRepository>(),
            CreateLocalizer()
        );

        Role? capturedPermitted = null;
        await roleRepo.AddAsync(
            Arg.Do<Role>(r => capturedPermitted = r),
            Arg.Any<CancellationToken>()
        );

        // 1. Cloner HAS crm.leads.view -> preserves DefaultLandingTarget & IsLandingEnforced
        var callerWithPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("roles.create", "crm.leads.view", "venue.bookings.view");

        var handler1 = new CloneRoleCommandHandler(
            roleRepo,
            callerWithPerm,
            CreateLocalizer(),
            landingTargetValidator: validator
        );
        var res1 = await handler1.Handle(
            new CloneRoleCommand(sourceRoleId, "Copy 1", "Copy 1", null, null),
            CancellationToken.None
        );

        res1.IsSuccess.Should().BeTrue();
        capturedPermitted.Should().NotBeNull();
        capturedPermitted!.DefaultLandingTarget.Should().Be("menu:crm-leads");
        capturedPermitted.IsLandingEnforced.Should().BeTrue();

        // 2. Cloner LACKS crm.leads.view -> resets DefaultLandingTarget = null, IsLandingEnforced = false
        Role? capturedStripped = null;
        await roleRepo.AddAsync(
            Arg.Do<Role>(r => capturedStripped = r),
            Arg.Any<CancellationToken>()
        );
        var callerWithoutPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("roles.create", "venue.bookings.view");

        var handler2 = new CloneRoleCommandHandler(
            roleRepo,
            callerWithoutPerm,
            CreateLocalizer(),
            landingTargetValidator: validator
        );
        var res2 = await handler2.Handle(
            new CloneRoleCommand(sourceRoleId, "Copy 2", "Copy 2", null, null),
            CancellationToken.None
        );

        res2.IsSuccess.Should().BeTrue();
        capturedStripped.Should().NotBeNull();
        capturedStripped!.DefaultLandingTarget.Should().BeNull();
        capturedStripped.IsLandingEnforced.Should().BeFalse();
    }

    [Fact]
    public void RoleMaps_AndRoleListMaps_IncludeLandingFieldsAndRowVersion()
    {
        var roleId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Sales Rep",
            NameAr = "مندوب مبيعات",
            Code = "SALES",
            Priority = 10,
            IsActive = true,
            IsTenantSuperAdmin = true,
            IsPermissionLocked = true,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(roleId).Returns("enc-role");
        idEncryption.Encrypt(tenantId).Returns("enc-tenant");
        var secureIds = new SecureIdMapper(new ScripeSecureIdCodec(idEncryption));
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<IReadOnlyList<RolePermissionResponse>>(Arg.Any<object>())
            .Returns(Array.Empty<RolePermissionResponse>());

        var detailDto = role.ToResponse(secureIds, mapper);
        var listDto = role.ToListItemResponse(secureIds);
        var adminRoleDto = new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = Guid.NewGuid(),
            RoleId = roleId,
            Role = role,
            TenantId = tenantId,
        }.ToResponse(secureIds);

        detailDto.DefaultLandingTarget.Should().Be("workspace:crm");
        detailDto.IsLandingEnforced.Should().BeTrue();
        detailDto.RowVersion.Should().Equal(role.RowVersion!);
        detailDto.Priority.Should().Be(10);
        detailDto.IsTenantSuperAdmin.Should().BeTrue();
        detailDto.IsPermissionLocked.Should().BeTrue();

        listDto.DefaultLandingTarget.Should().Be("workspace:crm");
        listDto.IsLandingEnforced.Should().BeTrue();
        listDto.Priority.Should().Be(10);
        listDto.IsTenantSuperAdmin.Should().BeTrue();
        listDto.IsPermissionLocked.Should().BeTrue();

        adminRoleDto.Priority.Should().Be(10);
        adminRoleDto.IsTenantSuperAdmin.Should().BeTrue();
        adminRoleDto.IsPermissionLocked.Should().BeTrue();
    }

    [Fact]
    public async Task LandingTargetValidator_RejectsTenantOnlyTargetsOnGlobalRole_AndSupportsAdminPreferences()
    {
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var crmWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            IsEnabled = true,
        };
        var usersItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "customer-accounts",
            NameEn = "Users",
            NameAr = "Users",
            Href = "/customer-accounts",
            IsActive = true,
            RequiresTenantContext = true,
        };
        var crmLeadsItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "Leads",
            Href = "/crm/leads",
            Resource = "crm.leads",
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };
        wsRepo.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(crmWs);
        menuRepo
            .GetBySlugAsync("customer-accounts", Arg.Any<CancellationToken>())
            .Returns(usersItem);

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());

        // Global role (TenantId == null) cannot point to TenantOnly/Module workspace or RequiresTenantContext item
        var globalWsRes = await validator.ValidateForRoleAsync(
            "workspace:crm",
            false,
            roleTenantId: null,
            rolePermissionCodes: null,
            isSystemRole: false,
            CancellationToken.None
        );
        var globalMenuRes = await validator.ValidateForRoleAsync(
            "menu:customer-accounts",
            false,
            roleTenantId: null,
            rolePermissionCodes: null,
            isSystemRole: false,
            CancellationToken.None
        );
        globalWsRes.IsFailure.Should().BeTrue();
        globalWsRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        globalMenuRes.IsFailure.Should().BeTrue();
        globalMenuRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // ValidateForAdminPreferenceAsync checks live evaluation state
        var lockedWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "venue",
            NameEn = "Venue",
            NameAr = "Venue",
            Type = WorkspaceType.Module,
            IsEnabled = true,
        };
        var evalCrm = new EvaluatedWorkspace(crmWs, true, false, null, null, 1, [], []);
        var evalLocked = new EvaluatedWorkspace(
            lockedWs,
            true,
            true,
            "SubscriptionRequired",
            null,
            0,
            [],
            []
        );
        var evalItem = new EvaluatedMenuItem(
            crmLeadsItem,
            crmWs,
            "crm",
            "/crm/leads",
            MenuAccessState.Authorized,
            null,
            true,
            false,
            false,
            ["view"]
        );
        var evaluation = new MenuAccessEvaluationResult(
            [evalCrm, evalLocked],
            new Dictionary<Guid, EvaluatedWorkspace>
            {
                [crmWs.Id] = evalCrm,
                [lockedWs.Id] = evalLocked,
            },
            [evalItem],
            ["/crm/leads"],
            new Dictionary<string, IReadOnlyList<string>> { ["crm"] = ["/crm/leads"] },
            [],
            new HashSet<string>(),
            new Dictionary<Guid, TenantMenuOverride>()
        );

        var l = CreateLocalizer();
        (await validator.ValidateForAdminPreferenceAsync("workspace:crm", evaluation, l))
            .IsSuccess.Should()
            .BeTrue();
        (await validator.ValidateForAdminPreferenceAsync("menu:crm-leads", evaluation, l))
            .IsSuccess.Should()
            .BeTrue();
        (await validator.ValidateForAdminPreferenceAsync("hub", evaluation, l))
            .IsSuccess.Should()
            .BeTrue();
        (await validator.ValidateForAdminPreferenceAsync("workspace:venue", evaluation, l))
            .IsFailure.Should()
            .BeTrue();
        (await validator.ValidateForAdminPreferenceAsync("overview", evaluation, l))
            .IsFailure.Should()
            .BeTrue();
    }

    [Fact]
    public async Task CreateAndUpdateRoleHandlers_PersistAndValidateLandingTargets()
    {
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();

        encryption.TryDecrypt("enc-tenant").Returns(tenantId);
        encryption.TryDecrypt("enc-role").Returns(roleId);
        encryption.Encrypt(Arg.Any<Guid>()).Returns("enc-new-role");
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "SCR",
                    Name = "SCRIPE",
                }
            );
        quota.CanCreateRoleAsync(tenantId, Arg.Any<CancellationToken>()).Returns(Result.Success());
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(CancellationToken.None)
            );
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        wsRepo
            .GetByKeyAsync("crm", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                }
            );
        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());

        Role? createdRole = null;
        await roleRepo.AddAsync(Arg.Do<Role>(r => createdRole = r), Arg.Any<CancellationToken>());

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("roles.create", "roles.update");

        var createHandler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            encryption,
            uow,
            quota,
            dataScope,
            caller,
            CreateLocalizer(),
            validator
        );

        var createRes = await createHandler.Handle(
            new CreateRoleCommand(
                "CRM Rep",
                "مندوب",
                "CRM_REP",
                null,
                null,
                "enc-tenant",
                5,
                "  Workspace:CRM ",
                true
            ),
            CancellationToken.None
        );

        createRes.IsSuccess.Should().BeTrue();
        createdRole.Should().NotBeNull();
        createdRole!.DefaultLandingTarget.Should().Be("workspace:crm");
        createdRole.IsLandingEnforced.Should().BeTrue();

        var existingRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Old",
            NameAr = "Old",
            Code = "OLD",
            Priority = 10,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(existingRole);
        var updateHandler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            encryption,
            uow,
            dataScope,
            caller,
            CreateLocalizer(),
            validator
        );

        var badUpdate = await updateHandler.Handle(
            new UpdateRoleCommand("enc-role", "New", "New", null, null, 10, "hub", true),
            CancellationToken.None
        );
        badUpdate.IsFailure.Should().BeTrue();
        badUpdate.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // Zero-permission role must NOT bypass PBAC to set overview (requires dashboard.view)
        var zeroPermOverview = await updateHandler.Handle(
            new UpdateRoleCommand("enc-role", "New", "New", null, null, 10, "overview", true),
            CancellationToken.None
        );
        zeroPermOverview.IsFailure.Should().BeTrue();
        zeroPermOverview.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        existingRole.RolePermissions.Add(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = Guid.NewGuid(),
                Permission = new Permission
                {
                    Resource = "dashboard",
                    Action = "view",
                    NameEn = "Dashboard View",
                    NameAr = "عرض لوحة المعلومات",
                },
            }
        );

        var okUpdate = await updateHandler.Handle(
            new UpdateRoleCommand("enc-role", "New", "New", null, null, 10, "overview", true),
            CancellationToken.None
        );
        okUpdate.IsSuccess.Should().BeTrue();
        existingRole.DefaultLandingTarget.Should().Be("overview");
        existingRole.IsLandingEnforced.Should().BeTrue();
    }

    [Fact]
    public void RoleCommandValidators_RejectInvalidLandingTargetsAndEnforcedHub()
    {
        var createValidator = new CreateRoleCommandValidator();
        var updateValidator = new UpdateRoleCommandValidator();

        var badCreate = createValidator.Validate(
            new CreateRoleCommand("A", "B", "CODE", null, null, null, 5, "/crm", false)
        );
        badCreate.IsValid.Should().BeFalse();

        var badEnforcedCreate = createValidator.Validate(
            new CreateRoleCommand("A", "B", "CODE", null, null, null, 5, "hub", true)
        );
        badEnforcedCreate.IsValid.Should().BeFalse();

        var badUpdate = updateValidator.Validate(
            new UpdateRoleCommand("id", "A", "B", null, null, 5, "default", true)
        );
        badUpdate.IsValid.Should().BeFalse();

        var okCreate = createValidator.Validate(
            new CreateRoleCommand("A", "B", "CODE", null, null, null, 5, "workspace:crm", true)
        );
        okCreate.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateMenuItem_NormalizesMixedCaseCustomSlug_AndRejectsInvalidCustomSlug()
    {
        await using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var menuRepo = new MenuItemRepository(db);
        var roleRepo = new RoleRepository(db);
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var uow = new IdentityUnitOfWork(db);

        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "old-custom",
            NameEn = "Custom",
            NameAr = "Custom",
            Href = "/custom/ops",
            IsSystem = false,
            IsActive = true,
        };
        var role = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "Ops",
            NameAr = "Ops",
            Code = "OPS",
            DefaultLandingTarget = "menu:old-custom",
            IsLandingEnforced = true,
        };
        await db.MenuItems.AddAsync(menuItem);
        await db.Roles.AddAsync(role);
        await db.SaveChangesAsync();

        var handler = new UpdateMenuItemCommandHandler(menuRepo, roleRepo, uow, CreateLocalizer());

        // 1. Mixed-case padded custom slug -> trimmed + lowercased on MenuItem & Role, resolvable via case-insensitive repository lookup
        var renameRes = await handler.Handle(
            new UpdateMenuItemCommand(
                menuItem.Id,
                "  Custom-Ops  ",
                "Custom",
                "Custom",
                "/custom/ops",
                "Star",
                1,
                null,
                null,
                null,
                null,
                true
            ),
            CancellationToken.None
        );

        renameRes.IsSuccess.Should().BeTrue();
        var savedMenu = await db.MenuItems.AsNoTracking().SingleAsync(m => m.Id == menuItem.Id);
        savedMenu.Slug.Should().Be("custom-ops");
        var savedRole = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == role.Id);
        savedRole.DefaultLandingTarget.Should().Be("menu:custom-ops");

        var caseInsensitiveLookup = await menuRepo.GetBySlugAsync(
            "  CUSTOM-OPS ",
            CancellationToken.None
        );
        caseInsensitiveLookup.Should().NotBeNull();
        caseInsensitiveLookup!.Id.Should().Be(menuItem.Id);

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var validated = await validator.ValidateForRoleAsync(
            "menu:custom-ops",
            true,
            roleTenantId: null,
            rolePermissionCodes: null,
            isSystemRole: false,
            CancellationToken.None
        );
        validated.IsSuccess.Should().BeTrue();
        validated.Value.Should().Be("menu:custom-ops");

        // 2. Invalid custom slug chars rejected cleanly before cascading onto Role.DefaultLandingTarget
        var invalidRes = await handler.Handle(
            new UpdateMenuItemCommand(
                menuItem.Id,
                "bad slug!",
                "Custom",
                "Custom",
                "/custom/ops",
                "Star",
                1,
                null,
                null,
                null,
                null,
                true
            ),
            CancellationToken.None
        );
        invalidRes.IsFailure.Should().BeTrue();
        invalidRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        var unchangedRole = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == role.Id);
        unchangedRole.DefaultLandingTarget.Should().Be("menu:custom-ops");

        // 3. FluentValidation enforces MaxLength(100) aligned with UpdateMenuItemRequest
        var cmdValidator = new UpdateMenuItemCommandValidator();
        var tooLongValidation = cmdValidator.Validate(
            new UpdateMenuItemCommand(
                menuItem.Id,
                new string('a', 101),
                "Custom",
                "Custom",
                "/custom/ops",
                "Star",
                1,
                null,
                null,
                null,
                null,
                true
            )
        );
        tooLongValidation.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateRole_ValidatesLandingTargetAgainstExistingRolePermissions_WhenRoleHasPermissions()
    {
        var roleId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("enc-role").Returns(roleId);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("roles.update");

        var crmPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
        };
        var existingRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "CRM Role",
            NameAr = "دور",
            Code = "CRM_ROLE",
            Priority = 10,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = crmPerm.Id,
                    Permission = crmPerm,
                    IsDeleted = false,
                },
            ],
        };
        roleRepo
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(existingRole);
        menuRepo
            .GetBySlugAsync("analytics-reports", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "analytics-reports",
                    NameEn = "Reports",
                    NameAr = "Reports",
                    Href = "/analytics/reports",
                    Resource = "analytics.reports",
                    IsActive = true,
                }
            );
        menuRepo
            .GetBySlugAsync("crm-leads", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "Leads",
                    Href = "/crm/leads",
                    Resource = "crm.leads",
                    IsActive = true,
                }
            );

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var handler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            encryption,
            uow,
            dataScope,
            caller,
            CreateLocalizer(),
            validator
        );

        var deniedRes = await handler.Handle(
            new UpdateRoleCommand(
                "enc-role",
                "CRM Role",
                "دور",
                null,
                null,
                10,
                "menu:analytics-reports",
                true
            ),
            CancellationToken.None
        );
        deniedRes.IsFailure.Should().BeTrue();
        deniedRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var allowedRes = await handler.Handle(
            new UpdateRoleCommand(
                "enc-role",
                "CRM Role",
                "دور",
                null,
                null,
                10,
                "menu:crm-leads",
                true
            ),
            CancellationToken.None
        );
        allowedRes.IsSuccess.Should().BeTrue();
        existingRole.DefaultLandingTarget.Should().Be("menu:crm-leads");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LandingTargetValidator_ValidatesControlCharHrefAndMenuAncestorChain()
    {
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());

        // 1. Control character in Href rejected via ValidateForRoleAsync -> IsValidInternalLeafHref
        menuRepo
            .GetBySlugAsync("bad-ctrl-href", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "bad-ctrl-href",
                    Href = "/crm/leads\n",
                    IsActive = true,
                }
            );
        var ctrlHrefRes = await validator.ValidateForRoleAsync(
            "menu:bad-ctrl-href",
            false,
            Guid.NewGuid(),
            null,
            false
        );
        ctrlHrefRes.IsFailure.Should().BeTrue();
        ctrlHrefRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // 2. Inactive parent rejects active child
        var inactiveParentId = Guid.NewGuid();
        var childUnderInactive = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "child-inactive-parent",
            Href = "/crm/child",
            ParentMenuItemId = inactiveParentId,
            IsActive = true,
        };
        menuRepo
            .GetBySlugAsync("child-inactive-parent", Arg.Any<CancellationToken>())
            .Returns(childUnderInactive);
        menuRepo
            .GetByIdAsync(inactiveParentId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = inactiveParentId,
                    Slug = "inactive-group",
                    IsActive = false,
                }
            );

        var inactiveParentRes = await validator.ValidateForRoleAsync(
            "menu:child-inactive-parent",
            false,
            Guid.NewGuid(),
            null,
            false
        );
        inactiveParentRes.IsFailure.Should().BeTrue();
        inactiveParentRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // 3. Deleted parent rejects active child
        var deletedParentId = Guid.NewGuid();
        var childUnderDeleted = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "child-deleted-parent",
            Href = "/crm/child",
            ParentMenuItemId = deletedParentId,
            IsActive = true,
        };
        menuRepo
            .GetBySlugAsync("child-deleted-parent", Arg.Any<CancellationToken>())
            .Returns(childUnderDeleted);
        menuRepo
            .GetByIdAsync(deletedParentId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = deletedParentId,
                    Slug = "deleted-group",
                    IsActive = true,
                    IsDeleted = true,
                }
            );

        var deletedParentRes = await validator.ValidateForRoleAsync(
            "menu:child-deleted-parent",
            false,
            Guid.NewGuid(),
            null,
            false
        );
        deletedParentRes.IsFailure.Should().BeTrue();
        deletedParentRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // 4. Parent cycle fails closed without looping
        var cycAId = Guid.NewGuid();
        var cycBId = Guid.NewGuid();
        var cycA = new MenuItem
        {
            Id = cycAId,
            Slug = "cycle-a",
            Href = "/crm/cycle",
            ParentMenuItemId = cycBId,
            IsActive = true,
        };
        var cycB = new MenuItem
        {
            Id = cycBId,
            Slug = "cycle-b",
            ParentMenuItemId = cycAId,
            IsActive = true,
        };
        menuRepo.GetBySlugAsync("cycle-a", Arg.Any<CancellationToken>()).Returns(cycA);
        menuRepo.GetByIdAsync(cycBId, Arg.Any<CancellationToken>()).Returns(cycB);
        menuRepo.GetByIdAsync(cycAId, Arg.Any<CancellationToken>()).Returns(cycA);

        var cycleRes = await validator.ValidateForRoleAsync(
            "menu:cycle-a",
            false,
            Guid.NewGuid(),
            null,
            false
        );
        cycleRes.IsFailure.Should().BeTrue();
        cycleRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        // 5. Platform-only ancestor rejected on tenant role; tenant-only ancestor rejected on global role
        var platformGroupId = Guid.NewGuid();
        menuRepo
            .GetBySlugAsync("child-under-platform", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "child-under-platform",
                    Href = "/platform/item",
                    ParentMenuItemId = platformGroupId,
                    IsActive = true,
                }
            );
        menuRepo
            .GetByIdAsync(platformGroupId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = platformGroupId,
                    Slug = "platform-group",
                    RequiresPlatformContext = true,
                    IsActive = true,
                }
            );

        var platformAncestorOnTenantRole = await validator.ValidateForRoleAsync(
            "menu:child-under-platform",
            false,
            Guid.NewGuid(),
            null,
            false
        );
        platformAncestorOnTenantRole.IsFailure.Should().BeTrue();
        platformAncestorOnTenantRole.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);

        var tenantGroupId = Guid.NewGuid();
        menuRepo
            .GetBySlugAsync("child-under-tenant", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "child-under-tenant",
                    Href = "/tenant/item",
                    ParentMenuItemId = tenantGroupId,
                    IsActive = true,
                }
            );
        menuRepo
            .GetByIdAsync(tenantGroupId, Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = tenantGroupId,
                    Slug = "tenant-group",
                    RequiresTenantContext = true,
                    IsActive = true,
                }
            );

        var tenantAncestorOnGlobalRole = await validator.ValidateForRoleAsync(
            "menu:child-under-tenant",
            false,
            null,
            null,
            false
        );
        tenantAncestorOnGlobalRole.IsFailure.Should().BeTrue();
        tenantAncestorOnGlobalRole.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
    }
}
