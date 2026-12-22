using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Events;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Regression tests ensuring Tenant Super Admin roles receive explicit <c>tenant_all</c>
/// record scope across edition syncs and multi-tenant membership switching, and that
/// <see cref="CloneRoleCommandHandler"/> preserves and ceiling-clamps <c>RecordScope</c>.
/// </summary>
public sealed class TenantSuperAdminAndRoleCloneRecordScopeTests
{
    [Fact]
    public async Task TenantMembershipContextResolver_ExplicitTenantSuperAdminWithNullRecordScope_DefaultsToTenantAllBoundGrant()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var crmLeadsReadId = Guid.NewGuid();
        var superRoleId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Enterprise Sports Club",
                Code = "enterprise-club",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "club.founder",
                Email = "founder@club.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.Add(
            new Permission
            {
                Id = crmLeadsReadId,
                Resource = "crm.leads",
                Action = "read",
                RequiredModule = "CRM",
                IsActive = true,
            }
        );
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = crmLeadsReadId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.Add(
            new Role
            {
                Id = superRoleId,
                NameEn = "Super Admin",
                NameAr = "المدير العام",
                Code = "T_CLUB_SUPER",
                TenantId = targetTenantId,
                IsTenantSuperAdmin = true,
                IsActive = true,
            }
        );
        // Simulate legacy or freshly synced row where RecordScope was NULL
        db.RolePermissions.Add(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superRoleId,
                PermissionId = crmLeadsReadId,
                ScopeOverride = "hierarchy",
                RecordScope = null,
                IsActive = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = "T_CLUB_SUPER",
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.Permissions.Should().Contain("crm.leads.read");
        context.PermissionRecordScopes.Should().NotBeNull();
        context.PermissionRecordScopes!["crm.leads.read"].Should().Be(RecordScopeNames.TenantAll);
        context.BoundGrants.Should().NotBeNull();
        context
            .BoundGrants!.Should()
            .Contain(g =>
                g.ActionCode == "crm.leads.read"
                && g.RecordScope == RecordScopeKind.TenantAll
                && g.TenantBinding.BoundTenantId == targetTenantId
                && g.TenantBinding.Kind == TenantBindingKind.MembershipExactTenant
            );
    }

    [Fact]
    public async Task SubscriptionChangedEventHandler_SyncSuperAdminRole_SetsExplicitTenantAllRecordScope()
    {
        var tenantId = Guid.NewGuid();
        var superRoleId = Guid.NewGuid();
        var perm1 = Guid.NewGuid();
        var perm2 = Guid.NewGuid();

        var tenantPermManager = Substitute.For<ITenantPermissionManager>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var permCache = Substitute.For<IAdminPermissionCache>();

        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "New SaaS Club",
                    Code = "new-saas-club",
                    IsActive = true,
                }
            );
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([perm1, perm2]);

        var superRole = new Role
        {
            Id = superRoleId,
            TenantId = tenantId,
            Code = "TENANT_SUPER_ADMIN",
            NameEn = "Super Admin",
            IsTenantSuperAdmin = true,
            IsPermissionLocked = true,
            IsActive = true,
        };
        roleRepo
            .GetTenantSuperAdminRoleAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(superRole);
        roleRepo
            .GetByIdIgnoringFiltersAsync(superRoleId, Arg.Any<CancellationToken>())
            .Returns(superRole);

        var persistedGrants = new List<RolePermission>();
        roleRepo
            .AddPermissionsDirectAsync(
                Arg.Do<IEnumerable<RolePermission>>(items => persistedGrants.AddRange(items)),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var handler = new SubscriptionChangedEventHandler(
            tenantPermManager,
            tenantPermRepo,
            tenantRepo,
            roleRepo,
            uow,
            permCache,
            NullLogger<SubscriptionChangedEventHandler>.Instance
        );

        var evt = new SubscriptionChangedEvent(
            TenantId: tenantId,
            EditionId: Guid.NewGuid(),
            EditionName: "Sports Enterprise",
            EndDate: DateTime.UtcNow.AddYears(1),
            EffectiveFeatures: new Dictionary<string, string> { ["CRM.Enabled"] = "true" },
            SubscriptionStatus: "Active",
            AssignedByAdminId: Guid.NewGuid()
        );

        await handler.Handle(
            new DomainEventNotification<SubscriptionChangedEvent>(evt),
            CancellationToken.None
        );

        persistedGrants.Should().HaveCount(2);
        persistedGrants.Should().OnlyContain(rp => rp.RecordScope == RecordScopeNames.TenantAll);
    }

    [Fact]
    public async Task CloneRoleCommandHandler_PreservesRecordScope_AndClampsAgainstNonSuperAdminCeiling()
    {
        var tenantId = Guid.NewGuid();
        var sourceRoleId = Guid.NewGuid();
        var permOppRead = Guid.NewGuid();
        var permLeadRead = Guid.NewGuid();

        var sourceRole = new Role
        {
            Id = sourceRoleId,
            TenantId = tenantId,
            Code = "SALES_MGR",
            NameEn = "Sales Manager",
            NameAr = "مدير مبيعات",
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = sourceRoleId,
                    PermissionId = permOppRead,
                    ScopeOverride = "own_tenant",
                    RecordScope = RecordScopeNames.TenantAll,
                    Permission = new Permission
                    {
                        Id = permOppRead,
                        Resource = "crm.opportunities",
                        Action = "read",
                        IsActive = true,
                    },
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = sourceRoleId,
                    PermissionId = permLeadRead,
                    ScopeOverride = "own_tenant",
                    RecordScope = RecordScopeNames.Team,
                    Permission = new Permission
                    {
                        Id = permLeadRead,
                        Resource = "crm.leads",
                        Action = "read",
                        IsActive = true,
                    },
                },
            ],
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(sourceRole);
        roleRepo
            .CodeExistsAsync(Arg.Any<string>(), tenantId, null, Arg.Any<CancellationToken>())
            .Returns(false);

        Role? createdRole = null;
        var persistedPermissions = new List<RolePermission>();
        roleRepo
            .AddAsync(Arg.Do<Role>(r => createdRole = r), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Role>());
        roleRepo
            .AddPermissionsDirectAsync(
                Arg.Do<IEnumerable<RolePermission>>(items => persistedPermissions.AddRange(items)),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.Permissions.Returns(
            new[] { "roles.create", "crm.opportunities.read", "crm.leads.read" }
        );
        currentUser.HasPermissionForTenant("roles.create", tenantId).Returns(true);
        currentUser.HasPermission("crm.opportunities.read").Returns(true);
        currentUser.HasPermission("crm.leads.read").Returns(true);
        currentUser.PermissionScopes.Returns(new Dictionary<string, string>());
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        // Caller only has Team scope on opportunities and Team scope on leads
        currentUser.PermissionRecordScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.opportunities.read"] = RecordScopeNames.Team,
                ["crm.leads.read"] = RecordScopeNames.Team,
            }
        );

        var localizer = Substitute.For<ILocalizer>();
        var handler = new CloneRoleCommandHandler(roleRepo, currentUser, localizer);

        var result = await handler.Handle(
            new CloneRoleCommand(
                sourceRoleId,
                "Cloned Manager",
                "مدير منسوخ",
                "Cloned desc",
                "وصف"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        createdRole.Should().NotBeNull();
        var oppGrant = persistedPermissions.Single(rp => rp.PermissionId == permOppRead);
        var leadGrant = persistedPermissions.Single(rp => rp.PermissionId == permLeadRead);

        // TenantAll on source must be clamped down to caller's Team ceiling
        oppGrant.RecordScope.Should().Be(RecordScopeNames.Team);
        // Team on source stays Team (never wiped to null)
        leadGrant.RecordScope.Should().Be(RecordScopeNames.Team);
    }
}
