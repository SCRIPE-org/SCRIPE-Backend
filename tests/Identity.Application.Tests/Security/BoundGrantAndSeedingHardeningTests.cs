using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using NSubstitute;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Adversarial regression suite verifying:
/// 1) DataScopeService returns empty tenant list when denied in ContextTenantId drill-down.
/// 2) FieldLevelSecurityMergeHelper never drops write-only role FLS restrictions when a read-only role is present.
/// 3) AdminSecurityService blocks tenantless non-protected PlatformAll escalation and projects ScopeGrant + OperationalScopeGrant constraints.
/// 4) RolePermissionAssignmentValidator and RoleAssignabilityGuard enforce fail-closed RecordScope ceilings.
/// 5) PermissionChecker enforces OrdinalIgnoreCase matching and blocks SystemProtected bypass on PAT / Membership context.
/// </summary>
public sealed class BoundGrantAndSeedingHardeningTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Fact]
    public async Task DataScopeService_DeniedInContextTenant_ReturnsEmptyTenantIds()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.ContextTenantId.Returns(TenantB);
        currentUser.TenantId.Returns(TenantB);
        currentUser.HasPermissionForTenant("crm.leads.read", TenantB).Returns(false);

        var sut = new DataScopeService(currentUser);

        var accessible = await sut.GetAccessibleTenantIdsAsync("crm.leads.read");
        accessible.Should().NotBeNull();
        accessible.Should().BeEmpty();
    }

    [Fact]
    public void FieldLevelSecurityMergeHelper_WriteOnlyRoleLock_NotDroppedByUnrestrictedReadRole()
    {
        var readRoleId = Guid.NewGuid();
        var writeRoleId = Guid.NewGuid();

        var grants = new[]
        {
            new RoleFieldRestrictionGrant(readRoleId, "crm.opportunities", "read", "[]"),
            new RoleFieldRestrictionGrant(
                writeRoleId,
                "crm.opportunities",
                "update",
                "[\"estimatedAmount\"]"
            ),
        };

        var merged = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(grants);
        merged.Should().ContainKey("crm.opportunities");
        merged["crm.opportunities"]
            .Should()
            .Contain(f => string.Equals(f, "estimatedAmount", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AdminSecurityService_TenantlessNonProtectedAdmin_CannotSynthesizePlatformAll_AndProjectsScopeGrants()
    {
        var branchId = Guid.NewGuid();
        var delegationId = Guid.NewGuid();
        var perm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "read",
            IsActive = true,
        };
        var branchPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "hrms.employees",
            Action = "read",
            IsActive = true,
        };
        var tenant = new Tenant
        {
            Id = TenantA,
            Code = "ACME",
            Name = "Acme Corp",
            IsActive = true,
        };

        var role = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            Code = "ROGUE_GLOBAL",
            NameEn = "Rogue",
            NameAr = "Rogue",
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = perm.Id,
                    Permission = perm,
                    ScopeOverride = "all_tenants",
                    RecordScope = "tenant_all",
                    IsActive = true,
                },
            ],
        };

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            IsProtected = false,
            IsSuperAdmin = false,
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    Role = role,
                    TenantId = null,
                    IsActive = true,
                },
            ],
        };

        var sut = new AdminSecurityService();
        var tokenData = sut.ExtractTokenData(admin);
        tokenData.BoundGrants.Should().BeEmpty();

        // Now attach TenantA, a Branch role + OperationalScopeGrant, and a ScopeGrant with DelegationId
        var tenantRole = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Code = "BRANCH_READER",
            NameEn = "Branch Reader",
            NameAr = "Branch Reader",
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = branchPerm.Id,
                    Permission = branchPerm,
                    RecordScope = RecordScopeNames.Branch,
                    IsActive = true,
                },
            ],
        };
        admin.TenantId = TenantA;
        admin.Tenant = tenant;
        tenant.TenantPermissions =
        [
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = TenantA,
                PermissionId = perm.Id,
                Permission = perm,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = TenantA,
                PermissionId = branchPerm.Id,
                Permission = branchPerm,
                IsActive = true,
            },
        ];
        admin.AdminRoles =
        [
            new UserRole
            {
                Id = Guid.NewGuid(),
                RoleId = tenantRole.Id,
                Role = tenantRole,
                TenantId = TenantA,
                IsActive = true,
            },
        ];
        admin.ActiveOperationalScopeGrants =
        [
            new OperationalScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                TenantId = TenantA,
                TargetKind = OperationalScopeTargetKind.Branch,
                TargetId = branchId,
            },
        ];
        admin.ActiveScopeGrants =
        [
            new ScopeGrant
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                TenantId = TenantA,
                PermissionId = perm.Id,
                Permission = perm,
                Scope = "own_tenant",
                RecordScope = RecordScopeNames.Team,
                DelegationId = delegationId,
            },
        ];

        var hydratedToken = sut.ExtractTokenData(admin);
        hydratedToken
            .BoundGrants.Should()
            .Contain(g =>
                g.ActionCode == "hrms.employees.read"
                && g.OrgConstraints.AllowedBranchIds != null
                && g.OrgConstraints.AllowedBranchIds.Contains(branchId)
            );
        hydratedToken
            .BoundGrants.Should()
            .Contain(g =>
                g.ActionCode == "crm.leads.read"
                && g.RecordScope == RecordScopeKind.Team
                && g.Provenance.SourceKind == GrantSourceKind.Delegation
                && g.Provenance.SourceId == delegationId
                && g.Provenance.DelegationId == delegationId
            );
    }

    [Fact]
    public async Task RolePermissionValidator_SubAdminMissingOrNullRecordScope_FailsClosedAgainstEscalation()
    {
        var roleId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var perm = new Permission
        {
            Id = permId,
            Resource = "crm.leads",
            Action = "read",
        };
        var role = new RoleEntity
        {
            Id = roleId,
            TenantId = TenantA,
            Code = "CUSTOM_REP",
            NameEn = "Custom Rep",
            NameAr = "Custom Rep",
            IsSystem = false,
            RolePermissions = [],
        };

        var caller = Substitute.For<ICurrentUser>();
        caller.IsSystemProtectedAdmin.Returns(false);
        caller.IsSuperAdmin.Returns(false);
        caller.TenantId.Returns(TenantA);
        caller.EffectiveTenantId.Returns(TenantA);
        caller.Permissions.Returns(["crm.leads.read"]);
        caller.HasPermissionForTenant("roles.manage_permissions", TenantA).Returns(true);
        caller.PermissionRecordScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );
        caller.PermissionScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );
        caller.RestrictedFields.Returns(
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        );

        var roleRepo = Substitute.For<IRoleRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var roleAudit = Substitute.For<IRoleAuditService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var cache = Substitute.For<ICacheService>();
        var reqFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        var secAudit = Substitute.For<IAuditService>();

        enc.TryDecrypt("enc-role").Returns(roleId);
        enc.TryDecrypt("enc-perm").Returns(permId);
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        permRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([perm]);
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns([permId]);
        guardian
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(CancellationToken.None)
            );

        var handler = new AssignPermissionsToRoleCommandHandler(
            roleRepo,
            permRepo,
            rolePermRepo,
            tenantPermRepo,
            enc,
            uow,
            caller,
            roleAudit,
            guardian,
            permCache,
            cache,
            CreateLocalizer(),
            reqFields,
            auditService: secAudit
        );

        var escalated = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                Permissions:
                [
                    new PermissionAssignment("enc-perm", null, null, RecordScopeNames.TenantAll),
                ]
            ),
            CancellationToken.None
        );

        escalated.IsFailure.Should().BeTrue();
        escalated.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task RoleAssignabilityGuard_BlocksAssigningSamePermissionRoleWithBroaderRecordScope()
    {
        var permId = Guid.NewGuid();
        var perm = new Permission
        {
            Id = permId,
            Resource = "crm.leads",
            Action = "read",
            IsActive = true,
        };
        var lowerPriorityWiderRole = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Code = "WIDER_READER",
            NameEn = "Wider",
            NameAr = "Wider",
            Priority = 90,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permId,
                    Permission = perm,
                    RecordScope = RecordScopeNames.TenantAll,
                },
            ],
        };

        var callerRole = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Code = "OWN_MANAGER",
            NameEn = "Own",
            NameAr = "Own",
            Priority = 40,
            RolePermissions =
            [
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    PermissionId = permId,
                    Permission = perm,
                    RecordScope = RecordScopeNames.Own,
                },
            ],
        };
        var callerAdminId = Guid.NewGuid();
        var callerAdmin = new global::Identity.Domain.Entities.User
        {
            Id = callerAdminId,
            TenantId = TenantA,
            AdminRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = callerAdminId,
                    RoleId = callerRole.Id,
                    Role = callerRole,
                    TenantId = TenantA,
                    IsActive = true,
                },
            ],
        };

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(callerAdminId);
        caller.TenantId.Returns(TenantA);
        caller.EffectiveTenantId.Returns(TenantA);
        caller.IsSystemProtectedAdmin.Returns(false);
        caller.IsSuperAdmin.Returns(false);
        caller.PermissionRecordScopes.Returns(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["crm.leads.read"] = RecordScopeNames.Own,
            }
        );

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetWithRolesAsync(callerAdminId, Arg.Any<CancellationToken>())
            .Returns(callerAdmin);
        roleRepo
            .GetWithPermissionsAsync(lowerPriorityWiderRole.Id, Arg.Any<CancellationToken>())
            .Returns(lowerPriorityWiderRole);

        var res = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roleRepo,
            adminRepo,
            caller,
            [lowerPriorityWiderRole],
            CreateLocalizer(),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public void PermissionChecker_PatAndMembership_DoNotBypassSystemProtected_AndAreCaseInsensitive()
    {
        var patUser = Substitute.For<ICurrentUser>();
        patUser.IsSystemProtectedAdmin.Returns(true);
        patUser.IsPersonalAccessToken.Returns(true);
        patUser.Permissions.Returns(["CRM.Leads.Read"]);

        var sutPat = new PermissionChecker(patUser);
        sutPat.HasPermission("crm.leads.read").Should().BeTrue();
        sutPat.HasPermission("crm.leads.delete").Should().BeFalse();

        var hostProtected = Substitute.For<ICurrentUser>();
        hostProtected.IsSystemProtectedAdmin.Returns(true);
        hostProtected.IsPersonalAccessToken.Returns(false);
        hostProtected.IsMembershipContext.Returns(false);
        hostProtected.Permissions.Returns(Array.Empty<string>());

        var sutHost = new PermissionChecker(hostProtected);
        sutHost.HasPermission("crm.leads.delete").Should().BeTrue();
    }
}
