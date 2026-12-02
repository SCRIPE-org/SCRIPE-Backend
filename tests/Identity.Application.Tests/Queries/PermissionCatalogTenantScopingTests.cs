using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Caching;
using Core.Application.Services;
using Identity.Application.DTOs.Permission;
using Identity.Application.Projections;
using Identity.Application.Queries.Permission;
using Identity.Application.Queries.Role;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Queries;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence.Seeding;
using NSubstitute;

namespace Identity.Application.Tests.Queries;

/// <summary>
/// Verifies tenant-scoped permission catalog filtering across
/// <see cref="GetPermissionsQueryHandler"/>, <see cref="GetGroupedPermissionsQueryHandler"/>,
/// <see cref="GetCurrentTenantAvailablePermissionsQueryHandler"/>,
/// <see cref="GetCurrentTenantAvailablePermissionsGroupedQueryHandler"/>,
/// <see cref="PermissionRepository"/>, and <see cref="IdentityMenuProvider"/> routes.
/// </summary>
public sealed partial class PermissionCatalogTenantScopingTests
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
                    new(
                        "editions",
                        "view",
                        "",
                        "",
                        "",
                        "",
                        "Billing",
                        "Entitlements",
                        "Entitlements.Editions.Enabled",
                        PlatformOnly: true
                    ),
                    new("crm.leads", "view", "", "", "", "", "CRM", "CRM", "CRM.Enabled"),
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
                    new(
                        "profile",
                        "view",
                        "",
                        "",
                        "",
                        "",
                        "Account",
                        "Identity",
                        IsGloballyAvailable: true
                    ),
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

        // 1. Authenticated Tenantless Host (TenantId == null && !IsMembershipContext): full catalog including PlatformOnly
        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.IsAuthenticated.Returns(true);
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
        var hostResult = await hostHandler.Handle(
            new GetPermissionsQuery(),
            CancellationToken.None
        );
        hostResult.IsSuccess.Should().BeTrue();
        hostResult
            .Value.Select(p => p.Code)
            .Should()
            .Equal(["profile.view", "editions.view", "crm.leads.view", "applistings.view"]);
        hostResult.Value.Single(p => p.Code == "editions.view").PlatformOnly.Should().BeTrue();
        hostResult.Value.Single(p => p.Code == "crm.leads.view").PlatformOnly.Should().BeFalse();

        // 2. Tenant caller: PlatformOnly & disabled Marketplace stripped; enabled CRM & global profile kept
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.IsAuthenticated.Returns(true);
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
        var tenantResult = await tenantHandler.Handle(
            new GetPermissionsQuery(),
            CancellationToken.None
        );
        tenantResult.IsSuccess.Should().BeTrue();
        tenantResult.Value.Select(p => p.Code).Should().Equal(["profile.view", "crm.leads.view"]);

        // 3. Standing membership without resolved tenant context: fails closed (empty)
        var brokenMembershipUser = Substitute.For<ICurrentUser>();
        brokenMembershipUser.IsAuthenticated.Returns(true);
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
}
