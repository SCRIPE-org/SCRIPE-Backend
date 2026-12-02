using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Application.Services;
using Identity.Application.DTOs.Permission;
using Identity.Application.Mapping;
using Identity.Application.Queries.Permission;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests.Queries;

public sealed partial class PermissionCatalogTenantScopingTests
{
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
        permRepo
            .GetByIdAsync(disabledModulePermId, Arg.Any<CancellationToken>())
            .Returns(allEntities[1]);
        permRepo
            .GetByIdAsync(enabledCrmPermId, Arg.Any<CancellationToken>())
            .Returns(allEntities[2]);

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
                    new(
                        "editions",
                        "view",
                        "",
                        "",
                        "",
                        "",
                        "Platform Billing",
                        "Entitlements",
                        "Entitlements.Editions.Enabled",
                        PlatformOnly: true
                    ),
                    new(
                        "applistings",
                        "view",
                        "",
                        "",
                        "",
                        "",
                        "Marketplace",
                        "Marketplace",
                        "Marketplace.Enabled"
                    ),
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
        hostUser.IsAuthenticated.Returns(true);
        hostUser.TenantId.Returns((Guid?)null);
        hostUser.EffectiveTenantId.Returns((Guid?)null);
        hostUser.IsMembershipContext.Returns(false);
        hostUser.HasPermission("tenants.view").Returns(true);
        hostUser.CanAccessTenant(targetTenantId).Returns(true);

        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.IsAuthenticated.Returns(true);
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
            .Returns(
                new TenantEntity
                {
                    Id = targetTenantId,
                    Name = "Target Club",
                    Code = "TARGET",
                }
            );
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
