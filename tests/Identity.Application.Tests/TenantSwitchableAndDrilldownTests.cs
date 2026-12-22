using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Tenant;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class TenantSwitchableAndDrilldownTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public TenantSwitchableAndDrilldownTests()
    {
        _ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
    }

    [Fact]
    public async Task GrantOperationalScope_AllowsNonProtectedPlatformAdminWithDrillDown_RejectsWithoutPermission()
    {
        var issuerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var eligibleAdminId = Guid.NewGuid();
        var ineligibleAdminId = Guid.NewGuid();
        var drillDownPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "tenants",
            Action = "drill_down",
        };

        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var admins = Substitute.For<IUserRepository>();
        var memberships = Substitute.For<ITenantMembershipRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        _currentUser.Id.Returns(issuerId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.HasPermission("identity_context.scopes_manage").Returns(true);
        _ids.TryDecrypt("tenant").Returns(tenantId);
        _ids.TryDecrypt("eligible").Returns(eligibleAdminId);
        _ids.TryDecrypt("ineligible").Returns(ineligibleAdminId);

        admins
            .GetByIdIgnoreFiltersAsync(eligibleAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = eligibleAdminId,
                    IsActive = true,
                    IsProtected = false,
                    IsSuperAdmin = false,
                    TenantId = null,
                }
            );
        admins
            .GetWithRolesAsync(eligibleAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = eligibleAdminId,
                    AdminRoles =
                    [
                        new UserRole
                        {
                            IsActive = true,
                            Role = new Role
                            {
                                RolePermissions =
                                [
                                    new RolePermission { Permission = drillDownPerm },
                                ],
                            },
                        },
                    ],
                }
            );

        admins
            .GetByIdIgnoreFiltersAsync(ineligibleAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = ineligibleAdminId,
                    IsActive = true,
                    IsProtected = false,
                    IsSuperAdmin = false,
                    TenantId = null,
                }
            );
        admins
            .GetWithRolesAsync(ineligibleAdminId, Arg.Any<CancellationToken>())
            .Returns(new global::Identity.Domain.Entities.User { Id = ineligibleAdminId, AdminRoles = [] });

        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GrantOperationalScopeCommandHandler(
            grants,
            admins,
            memberships,
            uow,
            _currentUser,
            _ids,
            _l,
            scopeAccessResolver: scopeResolver
        );

        var ok = await handler.Handle(
            new GrantOperationalScopeCommand(
                "eligible",
                OperationalScopeTargetKind.TenantContext,
                "tenant",
                "incident",
                DateTime.UtcNow.AddHours(2)
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();

        var denied = await handler.Handle(
            new GrantOperationalScopeCommand(
                "ineligible",
                OperationalScopeTargetKind.TenantContext,
                "tenant",
                "incident",
                DateTime.UtcNow.AddHours(2)
            ),
            CancellationToken.None
        );
        denied.IsSuccess.Should().BeFalse();
        denied.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetTenants_RestrictsTenantlessNonProtectedAdminToGrantedOrMemberTenantsOnly()
    {
        var adminId = Guid.NewGuid();
        var grantedTenantId = Guid.NewGuid();
        var memberTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        var grantRepo = Substitute.For<IOperationalScopeGrantRepository>();
        var membershipRepo = Substitute.For<ITenantMembershipRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        var mapper = Substitute.For<IMapper>();
        var pricing = Substitute.For<ISubscriptionPricingSummary>();

        grantRepo
            .GetActiveTenantContextTargetIdsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([grantedTenantId]);
        membershipRepo
            .GetActiveForAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([new TenantMembership { AdminId = adminId, MemberTenantId = memberTenantId }]);

        tenantRepo
            .GetPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                (
                    [
                        new Tenant
                        {
                            Id = grantedTenantId,
                            Name = "Granted",
                            Code = "granted",
                        },
                    ],
                    1
                )
            );
        mapper
            .Map<List<TenantListResponse>>(Arg.Any<object>())
            .Returns([new TenantListResponse("enc", "Granted", "granted", null, 0, true)]);
        pricing
            .GetForTenantsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, TenantPricingSummaryDto>());

        _currentUser.Id.Returns(adminId);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.HasPermission("tenants.view").Returns(true);

        var handler = new GetTenantsQueryHandler(
            tenantRepo,
            _ids,
            dataScope,
            _currentUser,
            mapper,
            pricing,
            _l,
            grantRepo,
            membershipRepo
        );

        var result = await handler.Handle(
            new GetTenantsQuery(1, 20, null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await tenantRepo
            .Received(1)
            .GetPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null
                    && ids.Contains(grantedTenantId)
                    && ids.Contains(memberTenantId)
                    && ids.Count == 2
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetSwitchableTenants_MatchesHierarchyGrantsAndScopeGrantSymmetry()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();

        var tenantRepo = Substitute.For<ITenantRepository>();
        var hierarchy = Substitute.For<ITenantHierarchyService>();
        var grants = Substitute.For<IOperationalScopeGrantRepository>();
        var scopeResolver = Substitute.For<IScopeGrantResolver>();

        // Hierarchy caller gets home + active descendants
        hierarchy
            .GetDescendantIdsAsync(homeTenantId, Arg.Any<CancellationToken>())
            .Returns([childTenantId]);
        tenantRepo
            .GetSwitchablePagedAsync(
                1,
                50,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                (
                    [
                        new Tenant
                        {
                            Id = homeTenantId,
                            Name = "Home Club",
                            Code = "home",
                            HierarchyLevel = 0,
                            IsActive = true,
                        },
                        new Tenant
                        {
                            Id = childTenantId,
                            Name = "Branch",
                            Code = "branch",
                            ParentTenantId = homeTenantId,
                            HierarchyLevel = 1,
                            IsActive = true,
                        },
                    ],
                    2
                )
            );

        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(homeTenantId);
        _currentUser.HasPermission("tenants.drill_down").Returns(true);

        var handler = new GetSwitchableTenantsQueryHandler(
            tenantRepo,
            hierarchy,
            grants,
            _ids,
            _currentUser,
            _l,
            scopeResolver
        );
        var hierarchyResult = await handler.Handle(
            new GetSwitchableTenantsQuery(null, 1, 50),
            CancellationToken.None
        );

        hierarchyResult.IsSuccess.Should().BeTrue();
        hierarchyResult.Value.Items.Should().HaveCount(2);
        hierarchyResult.Value.Items[1].ParentId.Should().Be($"enc_{homeTenantId:N}");
        hierarchyResult.Value.Items[0].Slug.Should().Be("home");
        hierarchyResult.Value.Items[0].Status.Should().Be("Active");

        // Tenantless non-protected caller with ScopeGrant(all_tenants) receives unrestricted active query
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        scopeResolver
            .GetActiveGrantAsync(adminId, "tenants.drill_down", Arg.Any<CancellationToken>())
            .Returns(new ActiveScopeGrant(DataScope.AllTenants, DateTime.UtcNow.AddHours(1)));
        tenantRepo
            .GetSwitchablePagedAsync(1, 50, "ahly", null, Arg.Any<CancellationToken>())
            .Returns(
                (
                    [
                        new Tenant
                        {
                            Id = childTenantId,
                            Name = "Al Ahly",
                            Code = "ahly",
                            IsActive = true,
                        },
                    ],
                    1
                )
            );

        var allResult = await handler.Handle(
            new GetSwitchableTenantsQuery("ahly", 1, 50),
            CancellationToken.None
        );
        allResult.IsSuccess.Should().BeTrue();
        allResult.Value.Items.Should().ContainSingle(i => i.Code == "ahly");
    }

    [Fact]
    public async Task MembershipContextResolver_EnforcesActiveTenantAndTargetEntitlementIntersection()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var activeTenantId = Guid.NewGuid();
        var suspendedTenantId = Guid.NewGuid();

        var venuesView = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "venues",
            Action = "view",
            IsActive = true,
            PlatformOnly = false,
        };
        var billingManage = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "billing",
            Action = "manage",
            IsActive = true,
            PlatformOnly = false,
        };
        var platformOnlyPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "tenants",
            Action = "create",
            IsActive = true,
            PlatformOnly = true,
        };

        var supportRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "TENANT_SUPPORT",
            NameEn = "Support",
            NameAr = "دعم",
            TenantId = activeTenantId,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission { Id = Guid.NewGuid(), PermissionId = venuesView.Id },
                new RolePermission { Id = Guid.NewGuid(), PermissionId = billingManage.Id },
                new RolePermission { Id = Guid.NewGuid(), PermissionId = platformOnlyPerm.Id },
            ],
        };

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "sup",
            Email = "sup@scripe.test",
            PasswordHash = "hash",
            IsActive = true,
            IsSuperAdmin = true,
        };

        var activeTenant = new Tenant
        {
            Id = activeTenantId,
            Name = "Active Club",
            Code = "active",
            IsActive = true,
            IsSuspended = false,
        };
        var suspendedTenant = new Tenant
        {
            Id = suspendedTenantId,
            Name = "Suspended Club",
            Code = "susp",
            IsActive = true,
            IsSuspended = true,
        };

        db.Permissions.AddRange(venuesView, billingManage, platformOnlyPerm);
        db.Tenants.AddRange(activeTenant, suspendedTenant);
        db.Users.Add(admin);
        db.Roles.Add(supportRole);
        // Active tenant is only entitled to venues.view (NOT billing.manage, and platformOnlyPerm is excluded)
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = activeTenantId,
                PermissionId = venuesView.Id,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = activeTenantId,
                PermissionId = platformOnlyPerm.Id,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = activeTenantId,
                EffectiveRoleCode = "TENANT_SUPPORT",
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = suspendedTenantId,
                EffectiveRoleCode = "TENANT_SUPPORT",
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);

        var suspendedResolved = await resolver.ResolveAsync(adminId, suspendedTenantId);
        suspendedResolved.Should().BeNull();

        var resolved = await resolver.ResolveAsync(adminId, activeTenantId);
        resolved.Should().NotBeNull();
        resolved!.Roles.Should().Equal(["TENANT_SUPPORT"]);
        resolved.Permissions.Should().BeEquivalentTo(["venues.view"]);
        resolved.Permissions.Should().NotContain("billing.manage").And.NotContain("tenants.create");
    }
}
