using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Application.Services;
using Identity.Application.DTOs.Permission;
using Identity.Application.Mapping;
using Identity.Application.Projections;
using Identity.Application.Queries.Menu;
using Identity.Application.Queries.Permission;
using Identity.Application.Queries.Role;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Queries;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;
using WorkspaceContextScope = Identity.Domain.Entities.WorkspaceContextScope;
using WorkspaceType = Identity.Domain.Entities.WorkspaceType;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Queries;

/// <summary>
/// Verifies tenant-scoped permission catalog filtering across
/// <see cref="GetPermissionsQueryHandler"/>, <see cref="GetGroupedPermissionsQueryHandler"/>,
/// <see cref="GetCurrentTenantAvailablePermissionsQueryHandler"/>,
/// <see cref="GetCurrentTenantAvailablePermissionsGroupedQueryHandler"/>,
/// <see cref="PermissionRepository"/>, and <see cref="IdentityMenuProvider"/> routes.
/// </summary>
public sealed class PermissionCatalogTenantScopingTests
{
    private sealed class StubPermissionProvider(
        string moduleName,
        IReadOnlyList<PermissionDefinition> definitions
    ) : IModulePermissionProvider
    {
        public string ModuleName => moduleName;

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    [Fact]
    public void PermissionCatalogQueries_DoNotImplementStaticCacheableMarker()
    {
        Assert.False(typeof(ICacheable).IsAssignableFrom(typeof(GetPermissionsQuery)));
        Assert.False(typeof(ICacheable).IsAssignableFrom(typeof(GetGroupedPermissionsQuery)));
        Assert.False(typeof(ICacheable).IsAssignableFrom(typeof(GetPermissionCategoriesQuery)));
    }

    [Fact]
    public async Task GetPermissionsQuery_ReturnsFullCatalogForHost_AndFiltersByFeaturesAndPlatformOnlyForTenantOrMembership()
    {
        using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var hostOnlyId = Guid.NewGuid();
        var crmLeadsId = Guid.NewGuid();
        var marketplaceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        db.Permissions.AddRange(
            new Permission
            {
                Id = hostOnlyId,
                Resource = "editions",
                Action = "view",
                Category = "Billing",
                RequiredModule = "Entitlements",
                RequiredFeature = "Entitlements.Editions.Enabled",
                PlatformOnly = true,
                DisplayOrder = 1,
            },
            new Permission
            {
                Id = crmLeadsId,
                Resource = "crm.leads",
                Action = "view",
                Category = "CRM",
                RequiredModule = "CRM",
                RequiredFeature = "CRM.Enabled",
                PlatformOnly = false,
                DisplayOrder = 2,
            },
            new Permission
            {
                Id = marketplaceId,
                Resource = "applistings",
                Action = "view",
                Category = "Marketplace",
                RequiredModule = "Marketplace",
                RequiredFeature = "Marketplace.Enabled",
                PlatformOnly = false,
                DisplayOrder = 3,
            },
            new Permission
            {
                Id = profileId,
                Resource = "profile",
                Action = "view",
                Category = "Account",
                RequiredModule = "Identity",
                PlatformOnly = false,
                DisplayOrder = 4,
            }
        );
        await db.SaveChangesAsync();

        var permRepo = new PermissionRepository(db);
        var projections = Substitute.For<IProjectionRegistry>();
        projections
            .Get<Permission, PermissionResponse>()
            .Returns(new PermissionResponseProjection());
        var projectionQuery = new PermissionListProjectionQuery(permRepo, projections);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc:{ci.Arg<Guid>()}");

        var catalog = new PermissionCatalogCache([
            new StubPermissionProvider(
                "Identity",
                [
                    new("editions", "view", "", "", "", "", "Billing", "Entitlements", "Entitlements.Editions.Enabled", PlatformOnly: true),
                    new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
                    new("applistings", "view", "", "", "", "", "Marketplace", "Marketplace", "Marketplace.Enabled"),
                    new("profile", "view", "", "", "", "", "Account", "Identity", IsGloballyAvailable: true),
                ]
            ),
        ]);

        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                string.Equals(
                    ci.ArgAt<string>(1),
                    "CRM.Enabled",
                    StringComparison.OrdinalIgnoreCase
                )
            );

        // 1. Tenantless Host (TenantId == null && !IsMembershipContext): full catalog including PlatformOnly
        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.TenantId.Returns((Guid?)null);
        hostUser.EffectiveTenantId.Returns((Guid?)null);
        hostUser.IsMembershipContext.Returns(false);

        var hostHandler = new GetPermissionsQueryHandler(
            projectionQuery,
            idEncryption,
            hostUser,
            featureChecker,
            catalog
        );
        var hostResult = await hostHandler.Handle(new GetPermissionsQuery(), CancellationToken.None);
        hostResult.IsSuccess.Should().BeTrue();
        hostResult.Value.Select(p => p.Code).Should().Equal([
            "profile.view",
            "editions.view",
            "crm.leads.view",
            "applistings.view",
        ]);
        hostResult.Value.Single(p => p.Code == "editions.view").PlatformOnly.Should().BeTrue();
        hostResult.Value.Single(p => p.Code == "crm.leads.view").PlatformOnly.Should().BeFalse();

        // 2. Tenant caller: PlatformOnly & disabled Marketplace stripped; enabled CRM & global profile kept
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(tenantId);
        tenantUser.EffectiveTenantId.Returns(tenantId);
        tenantUser.IsMembershipContext.Returns(false);

        var tenantHandler = new GetPermissionsQueryHandler(
            projectionQuery,
            idEncryption,
            tenantUser,
            featureChecker,
            catalog
        );
        var tenantResult = await tenantHandler.Handle(new GetPermissionsQuery(), CancellationToken.None);
        tenantResult.IsSuccess.Should().BeTrue();
        tenantResult.Value.Select(p => p.Code).Should().Equal([
            "profile.view",
            "crm.leads.view",
        ]);

        // 3. Standing membership without resolved tenant context: fails closed (empty)
        var brokenMembershipUser = Substitute.For<ICurrentUser>();
        brokenMembershipUser.TenantId.Returns((Guid?)null);
        brokenMembershipUser.EffectiveTenantId.Returns((Guid?)null);
        brokenMembershipUser.IsMembershipContext.Returns(true);

        var brokenMembershipHandler = new GetPermissionsQueryHandler(
            projectionQuery,
            idEncryption,
            brokenMembershipUser,
            featureChecker,
            catalog
        );
        var brokenMembershipResult = await brokenMembershipHandler.Handle(
            new GetPermissionsQuery(),
            CancellationToken.None
        );
        brokenMembershipResult.IsSuccess.Should().BeTrue();
        brokenMembershipResult.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task GroupedAndAvailablePermissionQueries_RespectHostFullCatalog_AndTenantLiveFeatureFiltering()
    {
        var allEntities = new List<Permission>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Resource = "tenants",
                Action = "create",
                Category = "Tenancy",
                RequiredModule = "Identity",
                RequiredFeature = "Tenancy.Enabled",
                PlatformOnly = true,
                DisplayOrder = 1,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Resource = "crm.leads",
                Action = "view",
                Category = "CRM",
                RequiredModule = "CRM",
                RequiredFeature = "CRM.Enabled",
                PlatformOnly = false,
                DisplayOrder = 2,
            },
            new()
            {
                Id = Guid.NewGuid(),
                Resource = "plugins_catalog",
                Action = "view",
                Category = "Plugins",
                RequiredModule = "Plugins",
                RequiredFeature = "Plugins.MarketplaceBrowse",
                PlatformOnly = false,
                DisplayOrder = 3,
            },
        };

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(allEntities);

        var tenantId = Guid.NewGuid();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        // Deliberately include all three IDs in TenantPermission pool to prove handler strips
        // PlatformOnly (tenants.create) and live-disabled (plugins_catalog.view) at runtime.
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(allEntities.Select(p => p.Id).ToList());

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc:{ci.Arg<Guid>()}");
        var secureIds = new SecureIdMapper(new ScripeSecureIdCodec(idEncryption));
        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<PermissionResponse>(Arg.Any<Permission>())
            .Returns(ci => ci.Arg<Permission>().ToResponse(secureIds));

        var catalog = new PermissionCatalogCache([
            new StubPermissionProvider(
                "Catalog",
                [
                    new("tenants", "create", "", "", "", "", "Tenancy", "Identity", "Tenancy.Enabled", PlatformOnly: true),
                    new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
                    new("plugins_catalog", "view", "", "", "", "", "Plugins", "Plugins", "Plugins.MarketplaceBrowse"),
                ]
            ),
        ]);

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                string.Equals(
                    ci.ArgAt<string>(1),
                    "CRM.Enabled",
                    StringComparison.OrdinalIgnoreCase
                )
            );

        // Host user sees full catalog across GetGroupedPermissions and GetCurrentTenantAvailablePermissions{,Grouped}
        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.TenantId.Returns((Guid?)null);
        hostUser.EffectiveTenantId.Returns((Guid?)null);
        hostUser.IsMembershipContext.Returns(false);

        var hostGrouped = await new GetGroupedPermissionsQueryHandler(
            permRepo,
            mapper,
            hostUser,
            featureChecker,
            catalog
        ).Handle(new GetGroupedPermissionsQuery(), CancellationToken.None);
        hostGrouped.IsSuccess.Should().BeTrue();
        hostGrouped
            .Value.SelectMany(m => m.Categories)
            .SelectMany(c => c.Permissions)
            .Select(p => p.Code)
            .Should()
            .Equal(["crm.leads.view", "tenants.create", "plugins_catalog.view"]);

        var hostAvailGrouped = await new GetCurrentTenantAvailablePermissionsGroupedQueryHandler(
            permRepo,
            tenantPermRepo,
            hostUser,
            mapper,
            featureChecker,
            catalog
        ).Handle(new GetCurrentTenantAvailablePermissionsGroupedQuery(), CancellationToken.None);
        hostAvailGrouped.IsSuccess.Should().BeTrue();
        hostAvailGrouped
            .Value.SelectMany(m => m.Categories)
            .SelectMany(c => c.Permissions)
            .Select(p => p.Code)
            .Should()
            .Equal(["crm.leads.view", "tenants.create", "plugins_catalog.view"]);

        // Tenant user sees only live-enabled, non-platform permissions across all endpoints
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(tenantId);
        tenantUser.EffectiveTenantId.Returns(tenantId);
        tenantUser.IsMembershipContext.Returns(false);

        var tenantGrouped = await new GetGroupedPermissionsQueryHandler(
            permRepo,
            mapper,
            tenantUser,
            featureChecker,
            catalog
        ).Handle(new GetGroupedPermissionsQuery(), CancellationToken.None);
        tenantGrouped.IsSuccess.Should().BeTrue();
        tenantGrouped
            .Value.SelectMany(m => m.Categories)
            .SelectMany(c => c.Permissions)
            .Select(p => p.Code)
            .Should()
            .Equal(["crm.leads.view"]);

        var tenantAvailGrouped = await new GetCurrentTenantAvailablePermissionsGroupedQueryHandler(
            permRepo,
            tenantPermRepo,
            tenantUser,
            mapper,
            featureChecker,
            catalog
        ).Handle(new GetCurrentTenantAvailablePermissionsGroupedQuery(), CancellationToken.None);
        tenantAvailGrouped.IsSuccess.Should().BeTrue();
        tenantAvailGrouped
            .Value.SelectMany(m => m.Categories)
            .SelectMany(c => c.Permissions)
            .Select(p => p.Code)
            .Should()
            .Equal(["crm.leads.view"]);

        var tenantAvailFlat = await new GetCurrentTenantAvailablePermissionsQueryHandler(
            permRepo,
            tenantPermRepo,
            tenantUser,
            mapper,
            featureChecker,
            catalog
        ).Handle(new GetCurrentTenantAvailablePermissionsQuery(), CancellationToken.None);
        tenantAvailFlat.IsSuccess.Should().BeTrue();
        tenantAvailFlat.Value.Select(p => p.Code).Should().Equal(["crm.leads.view"]);
    }

    [Fact]
    public async Task IdentityMenuProvider_ExposesAuditSecurityAndAlignedPayoutsForAuthorizedTenantAdmins()
    {
        var items = new IdentityMenuProvider()
            .GetMenuItems()
            .SelectMany(g => new[] { g }.Concat(g.Children ?? []))
            .ToList();

        var audit = items.Single(i => i.Slug == "audit");
        var security = items.Single(i => i.Slug == "security");
        var payouts = items.Single(i => i.Slug == "payouts");

        audit.Route.Should().Be("/audit");
        audit.Resource.Should().Be("audit");
        audit.FeatureFlag.Should().Be("Identity.Audit.Enabled");
        audit.RequiresPlatformContext.Should().BeFalse();

        security.Route.Should().Be("/security");
        security.Resource.Should().Be("security");
        security.FeatureFlag.Should().Be("Identity.SecurityPage.Enabled");
        security.RequiresPlatformContext.Should().BeFalse();

        payouts.Route.Should().Be("/entitlements/payouts");
        payouts.Resource.Should().Be("tenant_stripe_connect.view");
        payouts.FeatureFlag.Should().Be("Entitlements.TenantStripeConnect.Enabled");
        payouts.RequiresTenantContext.Should().BeTrue();

        items.Single(i => i.Slug == "my-stripe-account").FeatureFlag.Should().Be("Entitlements.TenantStripeConnect.Enabled");
        items.Single(i => i.Slug == "my-payment-methods").FeatureFlag.Should().Be("Entitlements.TenantGateways.Enabled");
        items.Single(i => i.Slug == "tenant-plans").FeatureFlag.Should().Be("Entitlements.TenantPlans.Enabled");
        items.Single(i => i.Slug == "user-subscriptions").FeatureFlag.Should().Be("Entitlements.UserSubscriptions.Enabled");
        items.Single(i => i.Slug == "tenant-feature-definitions").FeatureFlag.Should().Be("Entitlements.TenantPlans.Enabled");
        items.Single(i => i.Slug == "tenant-settings").FeatureFlag.Should().Be("Tenancy.Settings.Enabled");

        // Evaluate through MenuAccessEvaluator as a tenant admin holding aligned permissions and live enabled features
        var tenantId = Guid.NewGuid();
        var adminWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Administration",
            NameAr = "الإدارة",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            IsEnabled = true,
        };
        var activeItems = new[] { audit, security, payouts }
            .Select(def => new MenuItem
            {
                Id = Guid.NewGuid(),
                WorkspaceId = adminWs.Id,
                Slug = def.Slug,
                NameEn = def.NameEn,
                NameAr = def.NameAr,
                Href = def.Route,
                Resource = def.Resource,
                FeatureFlag = def.FeatureFlag,
                RequiresTenantContext = def.RequiresTenantContext,
                RequiresPlatformContext = def.RequiresPlatformContext,
                IsActive = true,
                Order = def.SortOrder,
            })
            .ToList();

        var enabledFeatureChecker = Substitute.For<IFeatureChecker>();
        enabledFeatureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var eval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: Guid.NewGuid(),
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: false,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [adminWs],
                ActiveMenuItems: activeItems,
                AdminPermissions: new HashSet<string>(
                    ["audit.view", "security.view", "tenant_stripe_connect.view"],
                    StringComparer.OrdinalIgnoreCase
                ),
                PlatformOnlyPermissions: new HashSet<string>(
                    ["billing.manage", "tenants.view"],
                    StringComparer.OrdinalIgnoreCase
                ),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
                FeatureChecker: enabledFeatureChecker
            ),
            CancellationToken.None
        );

        eval.AuthorizedRoutes.Should().Equal([
            "/audit",
            "/entitlements/payouts",
            "/security",
        ]);

        // Commercial tenant IsSuperAdmin with disabled edition flags must see FeatureDisabled (never Authorized)
        var disabledFeatureChecker = Substitute.For<IFeatureChecker>();
        disabledFeatureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var disabledEval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: Guid.NewGuid(),
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: true,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [adminWs],
                ActiveMenuItems: activeItems,
                AdminPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
                FeatureChecker: disabledFeatureChecker
            ),
            CancellationToken.None
        );

        disabledEval.AuthorizedRoutes.Should().BeEmpty();
        disabledEval.RouteDescriptors.Should().OnlyContain(d => d.AccessState == MenuAccessState.FeatureDisabled);
    }

    [Fact]
    public async Task PermissionCategoriesByIdAndTenantPermissionHandlers_EnforceTenantAndLiveFeatureScoping()
    {
        var platformPermId = Guid.NewGuid();
        var disabledModulePermId = Guid.NewGuid();
        var enabledCrmPermId = Guid.NewGuid();

        var allEntities = new List<Permission>
        {
            new()
            {
                Id = platformPermId,
                Resource = "editions",
                Action = "view",
                Category = "Platform Billing",
                RequiredModule = "Entitlements",
                RequiredFeature = "Entitlements.Editions.Enabled",
                PlatformOnly = true,
                DisplayOrder = 1,
            },
            new()
            {
                Id = disabledModulePermId,
                Resource = "applistings",
                Action = "view",
                Category = "Marketplace",
                RequiredModule = "Marketplace",
                RequiredFeature = "Marketplace.Enabled",
                PlatformOnly = false,
                DisplayOrder = 2,
            },
            new()
            {
                Id = enabledCrmPermId,
                Resource = "crm.leads",
                Action = "view",
                Category = "CRM",
                RequiredModule = "CRM",
                RequiredFeature = "CRM.Enabled",
                PlatformOnly = false,
                DisplayOrder = 3,
            },
        };

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(allEntities);
        permRepo.GetByIdAsync(platformPermId, Arg.Any<CancellationToken>()).Returns(allEntities[0]);
        permRepo.GetByIdAsync(disabledModulePermId, Arg.Any<CancellationToken>()).Returns(allEntities[1]);
        permRepo.GetByIdAsync(enabledCrmPermId, Arg.Any<CancellationToken>()).Returns(allEntities[2]);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc:{ci.Arg<Guid>()}");
        idEncryption.TryDecrypt("enc-plat").Returns(platformPermId);
        idEncryption.TryDecrypt("enc-mkt").Returns(disabledModulePermId);
        idEncryption.TryDecrypt("enc-crm").Returns(enabledCrmPermId);
        var secureIds = new SecureIdMapper(new ScripeSecureIdCodec(idEncryption));

        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<PermissionResponse>(Arg.Any<Permission>())
            .Returns(ci => ci.Arg<Permission>().ToResponse(secureIds));

        var catalog = new PermissionCatalogCache([
            new StubPermissionProvider(
                "Catalog",
                [
                    new("editions", "view", "", "", "", "", "Platform Billing", "Entitlements", "Entitlements.Editions.Enabled", PlatformOnly: true),
                    new("applistings", "view", "", "", "", "", "Marketplace", "Marketplace", "Marketplace.Enabled"),
                    new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
                ]
            ),
        ]);

        var targetTenantId = Guid.NewGuid();
        var callerHomeTenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(targetTenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                string.Equals(
                    ci.ArgAt<string>(1),
                    "CRM.Enabled",
                    StringComparison.OrdinalIgnoreCase
                )
            );
        featureChecker
            .IsEnabledAsync(callerHomeTenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.TenantId.Returns((Guid?)null);
        hostUser.EffectiveTenantId.Returns((Guid?)null);
        hostUser.IsMembershipContext.Returns(false);
        hostUser.HasPermission("tenants.view").Returns(true);
        hostUser.CanAccessTenant(targetTenantId).Returns(true);

        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(targetTenantId);
        tenantUser.EffectiveTenantId.Returns(targetTenantId);
        tenantUser.IsMembershipContext.Returns(false);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        // 1. GetPermissionCategoriesQueryHandler: Host gets all categories; Tenant gets only enabled non-platform categories
        var hostCats = await new GetPermissionCategoriesQueryHandler(
            permRepo,
            hostUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionCategoriesQuery(), CancellationToken.None);
        hostCats.IsSuccess.Should().BeTrue();
        hostCats.Value.Should().BeEquivalentTo(["CRM", "Marketplace", "Platform Billing"]);

        var tenantCats = await new GetPermissionCategoriesQueryHandler(
            permRepo,
            tenantUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionCategoriesQuery(), CancellationToken.None);
        tenantCats.IsSuccess.Should().BeTrue();
        tenantCats.Value.Should().Equal(["CRM"]);

        // 2. GetPermissionByIdQueryHandler: Tenant denied NotFound for PlatformOnly / disabled-feature permission
        var hostById = await new GetPermissionByIdQueryHandler(
            permRepo,
            idEncryption,
            mapper,
            localizer,
            hostUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionByIdQuery("enc-plat"), CancellationToken.None);
        hostById.IsSuccess.Should().BeTrue();

        var tenantPlatById = await new GetPermissionByIdQueryHandler(
            permRepo,
            idEncryption,
            mapper,
            localizer,
            tenantUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionByIdQuery("enc-plat"), CancellationToken.None);
        tenantPlatById.IsSuccess.Should().BeFalse();
        tenantPlatById.Error.Type.Should().Be(ErrorType.NotFound);

        var tenantDisabledById = await new GetPermissionByIdQueryHandler(
            permRepo,
            idEncryption,
            mapper,
            localizer,
            tenantUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionByIdQuery("enc-mkt"), CancellationToken.None);
        tenantDisabledById.IsSuccess.Should().BeFalse();
        tenantDisabledById.Error.Type.Should().Be(ErrorType.NotFound);

        var tenantEnabledById = await new GetPermissionByIdQueryHandler(
            permRepo,
            idEncryption,
            mapper,
            localizer,
            tenantUser,
            featureChecker,
            catalog
        ).Handle(new GetPermissionByIdQuery("enc-crm"), CancellationToken.None);
        tenantEnabledById.IsSuccess.Should().BeTrue();
        tenantEnabledById.Value.Code.Should().Be("crm.leads.view");

        // 3. GetTenantPermissions{,Grouped}QueryHandler: filters against explicit targetTenantId (not caller's tenant)
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(targetTenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantEntity { Id = targetTenantId, Name = "Target Club", Code = "TARGET" });
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(targetTenantId, Arg.Any<CancellationToken>())
            .Returns(allEntities.Select(p => p.Id).ToList());
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("tenants.view", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { targetTenantId });
        idEncryption.TryDecrypt("enc-target").Returns(targetTenantId);

        var flatTenantPerms = await new GetTenantPermissionsQueryHandler(
            tenantRepo,
            tenantPermRepo,
            permRepo,
            idEncryption,
            dataScope,
            hostUser,
            mapper,
            localizer,
            featureChecker,
            catalog
        ).Handle(new GetTenantPermissionsQuery("enc-target"), CancellationToken.None);
        flatTenantPerms.IsSuccess.Should().BeTrue();
        flatTenantPerms.Value.Select(p => p.Code).Should().Equal(["crm.leads.view"]);

        var groupedTenantPerms = await new GetTenantPermissionsGroupedQueryHandler(
            tenantRepo,
            tenantPermRepo,
            permRepo,
            idEncryption,
            dataScope,
            hostUser,
            mapper,
            localizer,
            featureChecker,
            catalog
        ).Handle(new GetTenantPermissionsGroupedQuery("enc-target"), CancellationToken.None);
        groupedTenantPerms.IsSuccess.Should().BeTrue();
        groupedTenantPerms
            .Value.SelectMany(m => m.Categories)
            .SelectMany(c => c.Permissions)
            .Select(p => p.Code)
            .Should()
            .Equal(["crm.leads.view"]);
    }

    [Fact]
    public async Task PermissionRepository_EmptyModuleList_ReturnsEmptyWithoutQuerying()
    {
        using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var repo = new PermissionRepository(db);

        var withCodes = await repo.GetByModulesWithCodesAndFeaturesAsync([]);
        var withFeatures = await repo.GetByModulesWithFeaturesAsync([]);

        withCodes.Should().BeEmpty();
        withFeatures.Should().BeEmpty();
    }
}
