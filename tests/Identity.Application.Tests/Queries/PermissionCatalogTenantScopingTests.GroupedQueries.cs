using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Security;
using Core.Application.Services;
using Identity.Application.DTOs.Permission;
using Identity.Application.Mapping;
using Identity.Application.Queries.Permission;
using Identity.Application.Queries.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries;

public sealed partial class PermissionCatalogTenantScopingTests
{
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
                    new(
                        "tenants",
                        "create",
                        "",
                        "",
                        "",
                        "",
                        "Tenancy",
                        "Identity",
                        "Tenancy.Enabled",
                        PlatformOnly: true
                    ),
                    new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
                    new(
                        "plugins_catalog",
                        "view",
                        "",
                        "",
                        "",
                        "",
                        "Plugins",
                        "Plugins",
                        "Plugins.MarketplaceBrowse"
                    ),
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

        // Authenticated Host user sees full catalog across GetGroupedPermissions and GetCurrentTenantAvailablePermissionsGrouped
        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.IsAuthenticated.Returns(true);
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

        // Authenticated Tenant user sees only live-enabled, non-platform permissions across all endpoints
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.IsAuthenticated.Returns(true);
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
}
