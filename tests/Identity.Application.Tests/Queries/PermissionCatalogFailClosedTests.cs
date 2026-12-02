using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Application.Services;
using Identity.Application.DTOs.Permission;
using Identity.Application.Mapping;
using Identity.Application.Projections;
using Identity.Application.Queries.Permission;
using Identity.Application.Queries.Role;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Queries;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;

namespace Identity.Application.Tests.Queries;

/// <summary>
/// Regression tests proving <see cref="PermissionCatalogTenantScopeHelper"/> and all
/// permission-catalog query handlers fail closed when <see cref="ICurrentUser"/> is
/// <see langword="null"/> or unauthenticated (<c>IsAuthenticated == false</c>), rather
/// than treating anonymous callers as an authenticated tenantless Host.
/// </summary>
public sealed class PermissionCatalogFailClosedTests
{
    private sealed class StubPermissionProvider(IReadOnlyList<PermissionDefinition> definitions)
        : IModulePermissionProvider
    {
        public string ModuleName => "Test";

        public IReadOnlyList<PermissionDefinition> GetPermissions() => definitions;
    }

    [Fact]
    public void TryResolveTenantFilterContext_FailsClosedOnNullAndUnauthenticated_AndAllowsOnlyAuthenticatedHost()
    {
        var tenantId = Guid.NewGuid();

        // 1. Null currentUser -> fails closed (filter = true, activeTenantId = null)
        PermissionCatalogTenantScopeHelper
            .TryResolveTenantFilterContext(null, out var nullTenantId)
            .Should()
            .BeTrue();
        nullTenantId.Should().BeNull();

        // 2. Unauthenticated tenantless caller -> fails closed
        var anonHost = Substitute.For<ICurrentUser>();
        anonHost.IsAuthenticated.Returns(false);
        anonHost.TenantId.Returns((Guid?)null);
        anonHost.EffectiveTenantId.Returns((Guid?)null);
        anonHost.IsMembershipContext.Returns(false);

        PermissionCatalogTenantScopeHelper
            .TryResolveTenantFilterContext(anonHost, out var anonHostTenantId)
            .Should()
            .BeTrue();
        anonHostTenantId.Should().BeNull();

        // 3. Unauthenticated caller with spoofed tenant context -> still fails closed
        var anonSpoofed = Substitute.For<ICurrentUser>();
        anonSpoofed.IsAuthenticated.Returns(false);
        anonSpoofed.TenantId.Returns(tenantId);
        anonSpoofed.EffectiveTenantId.Returns(tenantId);

        PermissionCatalogTenantScopeHelper
            .TryResolveTenantFilterContext(anonSpoofed, out var anonSpoofedTenantId)
            .Should()
            .BeTrue();
        anonSpoofedTenantId.Should().BeNull();

        // 4. Authenticated tenantless host -> full catalog (filter = false)
        var authHost = Substitute.For<ICurrentUser>();
        authHost.IsAuthenticated.Returns(true);
        authHost.TenantId.Returns((Guid?)null);
        authHost.EffectiveTenantId.Returns((Guid?)null);
        authHost.IsMembershipContext.Returns(false);

        PermissionCatalogTenantScopeHelper
            .TryResolveTenantFilterContext(authHost, out var authHostTenantId)
            .Should()
            .BeFalse();
        authHostTenantId.Should().BeNull();

        // 5. Authenticated tenant caller -> filters by active tenant
        var authTenant = Substitute.For<ICurrentUser>();
        authTenant.IsAuthenticated.Returns(true);
        authTenant.TenantId.Returns(tenantId);
        authTenant.EffectiveTenantId.Returns(tenantId);

        PermissionCatalogTenantScopeHelper
            .TryResolveTenantFilterContext(authTenant, out var resolvedTenantId)
            .Should()
            .BeTrue();
        resolvedTenantId.Should().Be(tenantId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AllPermissionCatalogQueryHandlers_FailClosed_WhenCallerIsNullOrUnauthenticated(
        bool useNullCurrentUser
    )
    {
        using var db = IdentityTestDbContextFactory.Create(tenantId: null);
        var permId = Guid.NewGuid();
        var perm = new Permission
        {
            Id = permId,
            Resource = "editions",
            Action = "view",
            Category = "Platform Billing",
            RequiredModule = "Entitlements",
            RequiredFeature = "Entitlements.Editions.Enabled",
            PlatformOnly = true,
            DisplayOrder = 1,
        };
        db.Permissions.Add(perm);
        await db.SaveChangesAsync();

        var permRepo = new PermissionRepository(db);
        var projections = Substitute.For<IProjectionRegistry>();
        projections
            .Get<Permission, PermissionResponse>()
            .Returns(new PermissionResponseProjection());
        var projectionQuery = new PermissionListProjectionQuery(permRepo, projections);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc:{ci.Arg<Guid>()}");
        idEncryption.TryDecrypt("enc-perm").Returns(permId);
        var secureIds = new SecureIdMapper(new ScripeSecureIdCodec(idEncryption));

        var mapper = Substitute.For<IMapper>();
        mapper
            .Map<PermissionResponse>(Arg.Any<Permission>())
            .Returns(ci => ci.Arg<Permission>().ToResponse(secureIds));

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var catalog = new PermissionCatalogCache([
            new StubPermissionProvider([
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
            ]),
        ]);

        ICurrentUser? caller = null;
        if (!useNullCurrentUser)
        {
            caller = Substitute.For<ICurrentUser>();
            caller.IsAuthenticated.Returns(false);
            caller.TenantId.Returns((Guid?)null);
            caller.EffectiveTenantId.Returns((Guid?)null);
            caller.IsMembershipContext.Returns(false);
        }

        // 1. GetPermissionsQueryHandler -> empty
        var flat = await new GetPermissionsQueryHandler(
            projectionQuery,
            idEncryption,
            caller,
            featureChecker,
            catalog
        ).Handle(new GetPermissionsQuery(), CancellationToken.None);
        flat.IsSuccess.Should().BeTrue();
        flat.Value.Should().BeEmpty();

        // 2. GetGroupedPermissionsQueryHandler -> empty
        var grouped = await new GetGroupedPermissionsQueryHandler(
            permRepo,
            mapper,
            caller,
            featureChecker,
            catalog
        ).Handle(new GetGroupedPermissionsQuery(), CancellationToken.None);
        grouped.IsSuccess.Should().BeTrue();
        grouped.Value.Should().BeEmpty();

        // 3. GetPermissionCategoriesQueryHandler -> empty
        var categories = await new GetPermissionCategoriesQueryHandler(
            permRepo,
            caller,
            featureChecker,
            catalog
        ).Handle(new GetPermissionCategoriesQuery(), CancellationToken.None);
        categories.IsSuccess.Should().BeTrue();
        categories.Value.Should().BeEmpty();

        // 4. GetPermissionByIdQueryHandler -> NotFound (no existence oracle)
        var byId = await new GetPermissionByIdQueryHandler(
            permRepo,
            idEncryption,
            mapper,
            localizer,
            caller,
            featureChecker,
            catalog
        ).Handle(new GetPermissionByIdQuery("enc-perm"), CancellationToken.None);
        byId.IsFailure.Should().BeTrue();
        byId.Error.Type.Should().Be(ErrorType.NotFound);

        // 5. GetCurrentTenantAvailablePermissionsQueryHandler -> empty
        var availFlat = await new GetCurrentTenantAvailablePermissionsQueryHandler(
            permRepo,
            tenantPermRepo,
            caller!,
            mapper,
            featureChecker,
            catalog
        ).Handle(new GetCurrentTenantAvailablePermissionsQuery(), CancellationToken.None);
        availFlat.IsSuccess.Should().BeTrue();
        availFlat.Value.Should().BeEmpty();

        // 6. GetCurrentTenantAvailablePermissionsGroupedQueryHandler -> empty
        var availGrouped = await new GetCurrentTenantAvailablePermissionsGroupedQueryHandler(
            permRepo,
            tenantPermRepo,
            caller!,
            mapper,
            featureChecker,
            catalog
        ).Handle(new GetCurrentTenantAvailablePermissionsGroupedQuery(), CancellationToken.None);
        availGrouped.IsSuccess.Should().BeTrue();
        availGrouped.Value.Should().BeEmpty();
    }
}
