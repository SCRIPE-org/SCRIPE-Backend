using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Caching;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Events;
using Identity.Application.Queries.User;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Events;

/// <summary>
/// Regression tests verifying feature-to-permission syncing across
/// <see cref="TenantPermissionManager"/>, <see cref="SubscriptionChangedEventHandler"/>,
/// subscription lifecycle cache invalidations across cancel/expire/suspend/resume handlers, and
/// live feature filtering across <see cref="GetCurrentPrincipalQueryHandler"/> and
/// <see cref="TenantMembershipContextResolver"/>.
/// </summary>
public sealed class SubscriptionSyncAndLifecycleCacheTests
{
    private sealed class StubProvider(params PermissionDefinition[] definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => definitions.FirstOrDefault()?.RequiredModule ?? "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    private static PermissionDefinition Def(
        string resource,
        string action,
        string module,
        string? requiredFeature = null,
        bool platformOnly = false,
        bool isGloballyAvailable = false
    ) =>
        new(
            Resource: resource,
            Action: action,
            DescriptionEn: $"{resource}.{action}",
            DescriptionAr: $"{resource}.{action}",
            NameEn: $"{resource}.{action}",
            NameAr: $"{resource}.{action}",
            RequiredModule: module,
            RequiredFeature: requiredFeature,
            PlatformOnly: platformOnly,
            IsGloballyAvailable: isGloballyAvailable
        );

    [Fact]
    public async Task TenantPermissionManager_RetainsGloballyAvailableModules_AndPreservesRoleAssignmentsAcrossDisableAndReEnable()
    {
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var permissionRepo = Substitute.For<IPermissionRepository>();
        var rolePermissionRepo = Substitute.For<IRolePermissionRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("profile", "view", "Identity", isGloballyAvailable: true),
                Def("tenants", "view_self", "Entitlements", isGloballyAvailable: true),
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled")
            ),
        ]);

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var profilePermId = Guid.NewGuid();
        var crmPermId = Guid.NewGuid();

        permissionRepo
            .GetByModulesWithCodesAndFeaturesAsync(
                Arg.Any<IEnumerable<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var modules = ci.Arg<IEnumerable<string>>()
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var rows =
                    new List<(Guid Id, string Code, string? RequiredFeature, bool PlatformOnly)>();
                if (modules.Contains("Identity"))
                    rows.Add((profilePermId, "profile.view", null, false));
                if (modules.Contains("CRM"))
                    rows.Add((crmPermId, "crm.leads.view", "CRM.Enabled", false));
                return rows;
            });
        permissionRepo
            .GetAllModuleTaggedIdsAsync(Arg.Any<CancellationToken>())
            .Returns([profilePermId, crmPermId]);

        var currentTenantPermIds = new List<Guid> { profilePermId, crmPermId };
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(_ => currentTenantPermIds.ToList());
        tenantPermRepo
            .GetAllIncludingDeletedAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([]);

        var manager = new TenantPermissionManager(
            tenantPermRepo,
            permissionRepo,
            rolePermissionRepo,
            unitOfWork,
            NullLogger<TenantPermissionManager>.Instance,
            catalog
        );

        // Disable CRM.Enabled while syncing another module ("CRM" list empty of CRM.Enabled=true -> disable)
        await manager.SyncPermissionsForModulesAsync(
            tenantId,
            ["Venue"],
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Venue.Enabled"] = "true",
                ["CRM.Enabled"] = "false",
            },
            adminId,
            CancellationToken.None
        );

        // Identity (IsGloballyAvailable) must have been queried via GetGloballyAvailableTenantModules & NOT removed!
        await tenantPermRepo
            .Received(1)
            .HardDeletePermissionsFromTenantsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(tenantId)),
                Arg.Is<IEnumerable<Guid>>(ids =>
                    ids.Contains(crmPermId) && !ids.Contains(profilePermId)
                ),
                Arg.Any<CancellationToken>()
            );

        // RolePermission rows MUST be preserved when feature is disabled so re-enable restores role access
        await rolePermissionRepo
            .DidNotReceiveWithAnyArgs()
            .HardDeletePermissionsFromTenantRolesAsync(default!, default!, default);

        // Re-enable CRM.Enabled -> crmPermId is re-granted cleanly
        currentTenantPermIds = [profilePermId];
        var added = new List<TenantPermission>();
        await tenantPermRepo.AddRangeAsync(
            Arg.Do<IEnumerable<TenantPermission>>(items => added.AddRange(items)),
            Arg.Any<CancellationToken>()
        );

        await manager.SyncPermissionsForModulesAsync(
            tenantId,
            ["CRM"],
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CRM.Enabled"] = "true",
            },
            adminId,
            CancellationToken.None
        );

        added.Select(p => p.PermissionId).Should().Contain(crmPermId);
    }

    [Fact]
    public async Task SubscriptionChangedEventHandler_DoesNotSilentlyExpandVenueIntoCatalogPricingOrFinance_AndSyncsSuperAdmin()
    {
        var tenantId = Guid.NewGuid();
        var superAdminRoleId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var tenantPermManager = Substitute.For<ITenantPermissionManager>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([permId]);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Academy",
                    Code = "academy",
                    IsActive = true,
                }
            );

        var superAdminRole = new Role
        {
            Id = superAdminRoleId,
            TenantId = tenantId,
            Code = "SUPER_ADMIN",
            NameEn = "Super Admin",
            NameAr = "المشرف الأعلى",
            IsPermissionLocked = true,
        };
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetTenantSuperAdminRoleAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);
        roleRepo
            .GetByIdIgnoringFiltersAsync(superAdminRoleId, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("pricing", "view", "CatalogPricing", requiredFeature: "CatalogPricing.Enabled"),
                Def("finance", "view", "Finance", requiredFeature: "Finance.Enabled"),
                Def("profile", "view", "Identity", isGloballyAvailable: true)
            ),
        ]);

        var permCache = Substitute.For<IAdminPermissionCache>();
        var handler = new SubscriptionChangedEventHandler(
            tenantPermManager,
            tenantPermRepo,
            tenantRepo,
            roleRepo,
            Substitute.For<IUnitOfWork>(),
            permCache,
            NullLogger<SubscriptionChangedEventHandler>.Instance,
            permissionCatalog: catalog
        );

        IEnumerable<string>? capturedModules = null;
        IReadOnlyDictionary<string, string>? capturedFeatures = null;
        tenantPermManager
            .SyncPermissionsForModulesAsync(
                tenantId,
                Arg.Do<IEnumerable<string>>(m => capturedModules = m.ToList()),
                Arg.Do<IReadOnlyDictionary<string, string>>(f => capturedFeatures = f),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((2, 0));

        await handler.Handle(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: Guid.NewGuid(),
                    EditionName: "venue-starter",
                    EndDate: DateTime.UtcNow.AddDays(30),
                    EffectiveFeatures: new Dictionary<string, string>
                    {
                        ["Venue.Enabled"] = "true",
                        ["Finance.Enabled"] = "false",
                    },
                    SubscriptionStatus: "Active"
                )
            ),
            CancellationToken.None
        );

        capturedModules.Should().NotBeNull();
        capturedModules!.Should().Contain("Venue");
        capturedModules.Should().NotContain("CatalogPricing");
        capturedModules.Should().Contain("Identity");
        capturedModules.Should().NotContain("Finance");
        capturedFeatures!["Finance.Enabled"].Should().Be("false");
        capturedFeatures.Should().NotContainKey("CatalogPricing.Enabled");

        await roleRepo
            .Received(1)
            .RemoveAllPermissionsDirectAsync(superAdminRoleId, Arg.Any<CancellationToken>());
        await roleRepo
            .Received(1)
            .AddPermissionsDirectAsync(
                Arg.Is<IEnumerable<RolePermission>>(rps =>
                    rps.Any(rp => rp.PermissionId == permId)
                ),
                Arg.Any<CancellationToken>()
            );
        permCache.Received(1).InvalidateAll();
    }

    [Fact]
    public async Task LifecycleEventHandlers_EvictFeatureAndAdminCachesForTenantAndDescendantsAfterSave()
    {
        var tenantId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Root",
            Code = "root",
            IsActive = true,
        };
        var child = new Tenant
        {
            Id = childId,
            Name = "Child",
            Code = "child",
            IsActive = true,
        };
        child.Suspend("Parent tenant suspended.", "ParentSuspended");

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetPagedAsync(1, 100)
            .ReturnsForAnyArgs(
                (
                    (IReadOnlyList<global::Identity.Domain.Entities.User>)
                        Array.Empty<global::Identity.Domain.Entities.User>(),
                    0
                )
            );

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenant);
        tenantRepo.GetByIdAsync(childId, Arg.Any<CancellationToken>()).Returns(child);
        tenantRepo.GetDescendantIdsAsync(tenantId, Arg.Any<CancellationToken>()).Returns([childId]);

        var permCache = Substitute.For<IAdminPermissionCache>();
        var featureInvalidator = Substitute.For<ITenantFeatureCacheInvalidator>();
        var uow = Substitute.For<IUnitOfWork>();
        var identityUow = Substitute.For<IIdentityUnitOfWork>();

        // Suspend
        await new SubscriptionSuspendedEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionSuspendedEventHandler>.Instance,
            permissionCache: permCache,
            featureCacheInvalidator: featureInvalidator
        ).Handle(
            new DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(tenantId, "late payment")
            ),
            CancellationToken.None
        );

        // Cancel
        tenant.Reactivate();
        await new SubscriptionCanceledEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionCanceledEventHandler>.Instance,
            permissionCache: permCache,
            featureCacheInvalidator: featureInvalidator
        ).Handle(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(tenantId, "canceled")
            ),
            CancellationToken.None
        );

        // Expire
        tenant.Reactivate();
        await new SubscriptionExpiredEventHandler(
            adminRepo,
            tenantRepo,
            identityUow,
            NullLogger<SubscriptionExpiredEventHandler>.Instance,
            permissionCache: permCache,
            featureCacheInvalidator: featureInvalidator
        ).Handle(
            new DomainEventNotification<SubscriptionExpiredEvent>(
                new SubscriptionExpiredEvent(tenantId, Guid.NewGuid(), "pro", DateTime.UtcNow)
            ),
            CancellationToken.None
        );

        // Resume
        await new SubscriptionResumedEventHandler(
            adminRepo,
            tenantRepo,
            uow,
            NullLogger<SubscriptionResumedEventHandler>.Instance,
            permissionCache: permCache,
            featureCacheInvalidator: featureInvalidator
        ).Handle(
            new DomainEventNotification<SubscriptionResumedEvent>(
                new SubscriptionResumedEvent(tenantId)
            ),
            CancellationToken.None
        );

        featureInvalidator.Received(4).InvalidateTenant(tenantId);
        featureInvalidator.Received(4).InvalidateTenant(childId);
        permCache.Received(4).InvalidateAll();
    }

    [Fact]
    public async Task PrincipalAndMembershipResolvers_FilterOutFeatureDisabledPermissionsAndDerivedMaps()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        var catalog = new PermissionCatalogCache([
            new StubProvider(
                Def("tenants", "view_self", "Identity", isGloballyAvailable: true),
                Def("crm.leads", "view", "CRM", requiredFeature: "CRM.Enabled"),
                Def(
                    "billing",
                    "manage",
                    "Entitlements",
                    requiredFeature: "Entitlements.Billing.Enabled",
                    platformOnly: true
                )
            ),
        ]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(targetTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        featureChecker
            .IsEnabledAsync(homeTenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        // 1. GetCurrentPrincipalQueryHandler strips CRM + PlatformOnly while preserving IsGloballyAvailable
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var adminRepo = Substitute.For<IUserRepository>();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = homeTenantId,
            Username = "member-admin",
            Email = "member@test.local",
            PasswordHash = "hash",
            IsActive = true,
            IsAccountActivated = true,
            Tenant = new Tenant
            {
                Id = homeTenantId,
                Code = "HOME",
                Name = "Home",
                IsActive = true,
            },
        };
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.ClaimTenantId.Returns(homeTenantId);
        currentUser.EffectiveTenantId.Returns(targetTenantId);
        currentUser.TenantId.Returns(targetTenantId);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.Permissions.Returns(
            new HashSet<string>(
                ["tenants.view_self", "crm.leads.view", "billing.manage"],
                StringComparer.OrdinalIgnoreCase
            )
        );
        currentUser.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["tenants.view_self"] = "own",
                ["crm.leads.view"] = "own",
            }
        );

        var adminSecurityService = Substitute.For<IUserSecurityService>();
        adminSecurityService
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["ROLE"],
                    ["crm.leads.view"],
                    homeTenantId,
                    $"/{homeTenantId}/",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<UserResponse>(admin)
            .Returns(
                new UserResponse(
                    adminId.ToString("N"),
                    "member-admin",
                    "Test",
                    "Admin",
                    null,
                    "member@test.local",
                    null,
                    true,
                    null,
                    DateTime.UtcNow,
                    null,
                    null,
                    [],
                    [],
                    homeTenantId.ToString("N"),
                    "Home",
                    false,
                    false,
                    true,
                    false
                )
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var queryHandler = new GetCurrentPrincipalQueryHandler(
            adminRepo,
            currentUser,
            mapper,
            localizer,
            memCache,
            adminSecurityService,
            Substitute.For<IAdminPermissionCache>(),
            featureChecker,
            catalog
        );

        var principalResult = await queryHandler.Handle(
            new GetCurrentPrincipalQuery(),
            CancellationToken.None
        );
        principalResult.IsSuccess.Should().BeTrue();
        principalResult.Value.Permissions.Should().Equal(["tenants.view_self"]);

        // 2. TenantMembershipContextResolver strips crm.leads.view + its PermissionScopes + RestrictedFields
        await using var db = IdentityTestDbContextFactory.Create(null);
        var selfPermId = Guid.NewGuid();
        var crmPermId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Target",
                Code = "target",
                IsActive = true,
            }
        );
        db.Users.Add(admin);
        db.Permissions.AddRange(
            new Permission
            {
                Id = selfPermId,
                Resource = "tenants",
                Action = "view_self",
                RequiredModule = "Identity",
                IsActive = true,
            },
            new Permission
            {
                Id = crmPermId,
                Resource = "crm.leads",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            }
        );
        db.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = selfPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = crmPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.Add(
            new Role
            {
                Id = roleId,
                NameEn = "Sales",
                NameAr = "مبيعات",
                Code = "SALES",
                TenantId = targetTenantId,
                IsActive = true,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = selfPermId,
                ScopeOverride = "own",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = crmPermId,
                ScopeOverride = "own",
                RestrictedFieldsJson = "[\"phone\"]",
                IsActive = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = "SALES",
                GrantedAt = DateTime.UtcNow,
                GrantedByUserId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var membershipContext = await new TenantMembershipContextResolver(
            db,
            featureChecker,
            catalog
        ).ResolveAsync(adminId, targetTenantId);

        membershipContext.Should().NotBeNull();
        membershipContext!.Permissions.Should().Equal(["tenants.view_self"]);
        membershipContext.PermissionScopes.Should().ContainKey("tenants.view_self");
        membershipContext.PermissionScopes.Should().NotContainKey("crm.leads.view");
        membershipContext.RestrictedFields.Should().NotContainKey("crm.leads");
    }
}
