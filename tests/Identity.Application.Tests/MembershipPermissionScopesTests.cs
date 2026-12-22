using AstraFlow.Assertions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Services;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies <see cref="TenantMembershipContextResolver"/> computes target-tenant
/// <c>PermissionScopes</c> accurately across explicit roles and multi-role inherited memberships.
/// </summary>
public sealed class MembershipPermissionScopesTests
{
    [Fact]
    public async Task ResolveAsync_ExplicitRole_CapturesOwnScope_AndExcludesUnentitledPermissions()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var entitledPermId = Guid.NewGuid();
        var unentitledPermId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Target Academy",
                Code = "target-academy",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "support.agent",
                Email = "support@scripe.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.AddRange(
            new Permission
            {
                Id = entitledPermId,
                Resource = "work-items",
                Action = "view",
                RequiredModule = "WorkManagement",
                IsActive = true,
            },
            new Permission
            {
                Id = unentitledPermId,
                Resource = "crm.deals",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            }
        );
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = entitledPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.Add(
            new Role
            {
                Id = roleId,
                NameEn = "Support Own",
                NameAr = "دعم خاص",
                Code = "SUPPORT_OWN",
                TenantId = targetTenantId,
                IsActive = true,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = entitledPermId,
                ScopeOverride = "own",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = unentitledPermId,
                ScopeOverride = "own",
                IsActive = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = "SUPPORT_OWN",
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.Permissions.Should().Contain("work-items.view");
        context.Permissions.Should().NotContain("crm.deals.view");
        context.PermissionScopes.Should().NotBeNull();
        context.PermissionScopes!["work-items.view"].Should().Be("own");
        context.PermissionScopes.Should().NotContainKey("crm.deals.view");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("all", false)]
    [InlineData("own_tenant", false)]
    [InlineData(null, true)]
    [InlineData("all", true)]
    public async Task ResolveAsync_InheritedMultiRole_UnrestrictedOrWiderGrantBeatsOwn_RegardlessOfOrder(
        string? secondRoleScope,
        bool widerRoleFirst
    )
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var ownRoleId = Guid.NewGuid();
        var widerRoleId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Target Club",
                Code = "target-club",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "multi.role.admin",
                Email = "multi@scripe.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.Add(
            new Permission
            {
                Id = permId,
                Resource = "work-items",
                Action = "view",
                RequiredModule = "WorkManagement",
                IsActive = true,
            }
        );
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = permId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );

        var firstRoleId = widerRoleFirst ? widerRoleId : ownRoleId;
        var firstScope = widerRoleFirst ? secondRoleScope : "own";
        var secondRoleId = widerRoleFirst ? ownRoleId : widerRoleId;
        var secondScope = widerRoleFirst ? "own" : secondRoleScope;

        db.Roles.AddRange(
            new Role
            {
                Id = firstRoleId,
                NameEn = "Role One",
                NameAr = "دور ١",
                Code = "ROLE_ONE",
                TenantId = targetTenantId,
                IsActive = true,
            },
            new Role
            {
                Id = secondRoleId,
                NameEn = "Role Two",
                NameAr = "دور ٢",
                Code = "ROLE_TWO",
                TenantId = targetTenantId,
                IsActive = true,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = firstRoleId,
                PermissionId = permId,
                ScopeOverride = firstScope,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = secondRoleId,
                PermissionId = permId,
                ScopeOverride = secondScope,
                IsActive = true,
            }
        );
        db.AdminRoles.Add(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = firstRoleId,
                IsActive = true,
            }
        );
        db.UserGroups.Add(
            new UserGroup
            {
                Id = groupId,
                NameEn = "Ops Group",
                NameAr = "مجموعة",
                Code = "OPS_GROUP",
                TenantId = targetTenantId,
                IsActive = true,
            }
        );
        db.AdminUserGroups.Add(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = groupId,
            }
        );
        db.UserGroupRoles.Add(
            new UserGroupRole
            {
                Id = Guid.NewGuid(),
                UserGroupId = groupId,
                RoleId = secondRoleId,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = null,
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.Permissions.Should().Contain("work-items.view");
        if (string.IsNullOrWhiteSpace(secondRoleScope))
        {
            context.PermissionScopes.Should().NotContainKey("work-items.view");
        }
        else
        {
            context.PermissionScopes!["work-items.view"].Should().Be(secondRoleScope);
        }
    }

    [Fact]
    public async Task ResolveAsync_InheritedMultiRole_UnrelatedRoleDoesNotWidenOwnScope()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var workItemsPermId = Guid.NewGuid();
        var leadsPermId = Guid.NewGuid();
        var ownRoleId = Guid.NewGuid();
        var otherRoleId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Target Org",
                Code = "target-org",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "scoped.admin",
                Email = "scoped@scripe.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.AddRange(
            new Permission
            {
                Id = workItemsPermId,
                Resource = "work-items",
                Action = "view",
                RequiredModule = "WorkManagement",
                IsActive = true,
            },
            new Permission
            {
                Id = leadsPermId,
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
                PermissionId = workItemsPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = leadsPermId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.AddRange(
            new Role
            {
                Id = ownRoleId,
                NameEn = "Task Agent",
                NameAr = "وكيل مهام",
                Code = "TASK_AGENT",
                TenantId = targetTenantId,
                IsActive = true,
            },
            new Role
            {
                Id = otherRoleId,
                NameEn = "CRM Viewer",
                NameAr = "مشاهد",
                Code = "CRM_VIEWER",
                TenantId = targetTenantId,
                IsActive = true,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = ownRoleId,
                PermissionId = workItemsPermId,
                ScopeOverride = "own",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = otherRoleId,
                PermissionId = leadsPermId,
                ScopeOverride = null,
                IsActive = true,
            }
        );
        db.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = ownRoleId,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = otherRoleId,
                IsActive = true,
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = null,
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.PermissionScopes!["work-items.view"].Should().Be("own");
        context.PermissionScopes.Should().NotContainKey("crm.leads.view");
    }

    [Fact]
    public async Task ResolveAsync_InheritedRolesAndActiveGroupRestrictions_ComputesIntersectedRoleFlsPlusUnionGroupCaps()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var oppViewId = Guid.NewGuid();
        var leadsViewId = Guid.NewGuid();
        var unentitledId = Guid.NewGuid();
        var roleRepId = Guid.NewGuid();
        var roleMgrId = Guid.NewGuid();
        var inactiveRoleId = Guid.NewGuid();
        var activeGroupId = Guid.NewGuid();
        var inactiveGroupId = Guid.NewGuid();

        db.Tenants.Add(
            new Tenant
            {
                Id = targetTenantId,
                Name = "Standing Target",
                Code = "standing-target",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "group.member",
                Email = "group.member@scripe.test",
                PasswordHash = "hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.AddRange(
            new Permission
            {
                Id = oppViewId,
                Resource = "crm.opportunities",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            },
            new Permission
            {
                Id = leadsViewId,
                Resource = "crm.leads",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            },
            new Permission
            {
                Id = unentitledId,
                Resource = "finance.payments",
                Action = "view",
                RequiredModule = "Finance",
                IsActive = true,
            }
        );
        db.TenantPermissions.AddRange(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = oppViewId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            },
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = leadsViewId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.AddRange(
            new Role
            {
                Id = roleRepId,
                NameEn = "CRM Rep",
                NameAr = "مندوب",
                Code = "CRM_REP",
                TenantId = targetTenantId,
                IsActive = true,
            },
            new Role
            {
                Id = roleMgrId,
                NameEn = "CRM Manager",
                NameAr = "مدير",
                Code = "CRM_MANAGER",
                TenantId = targetTenantId,
                IsActive = true,
            },
            new Role
            {
                Id = inactiveRoleId,
                NameEn = "Inactive",
                NameAr = "معطل",
                Code = "INACTIVE_ROLE",
                TenantId = targetTenantId,
                IsActive = false,
            }
        );
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleRepId,
                PermissionId = oppViewId,
                RestrictedFieldsJson = """["margin","cost","discount"]""",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleRepId,
                PermissionId = leadsViewId,
                RestrictedFieldsJson = """["email"]""",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleMgrId,
                PermissionId = oppViewId,
                RestrictedFieldsJson = """["cost"]""",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = roleMgrId,
                PermissionId = unentitledId,
                RestrictedFieldsJson = """["iban"]""",
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = inactiveRoleId,
                PermissionId = oppViewId,
                RestrictedFieldsJson = null,
                IsActive = true,
            }
        );
        db.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = roleRepId,
                TenantId = targetTenantId,
                InheritToChildren = true,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = roleMgrId,
                TenantId = targetTenantId,
                InheritToChildren = true,
                IsActive = true,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = inactiveRoleId,
                TenantId = targetTenantId,
                InheritToChildren = true,
                IsActive = true,
            }
        );
        db.UserGroups.AddRange(
            new UserGroup
            {
                Id = activeGroupId,
                NameEn = "Restricted Export",
                NameAr = "تصدير مقيد",
                Code = "RESTRICTED_EXPORT",
                TenantId = targetTenantId,
                IsActive = true,
            },
            new UserGroup
            {
                Id = inactiveGroupId,
                NameEn = "Inactive Group",
                NameAr = "مجموعة معطلة",
                Code = "INACTIVE_GROUP",
                TenantId = targetTenantId,
                IsActive = false,
            }
        );
        db.AdminUserGroups.AddRange(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = activeGroupId,
            },
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = inactiveGroupId,
            }
        );
        db.UserGroupRestrictions.AddRange(
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = activeGroupId,
                PermissionCode = "crm.opportunities.export",
                RestrictedFieldsJson = """["secretMargin"]""",
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = activeGroupId,
                PermissionCode = "crm.opportunities.view",
                RestrictedFieldsJson = """["deletedShouldIgnore"]""",
                IsDeleted = true,
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = inactiveGroupId,
                PermissionCode = "crm.opportunities.view",
                RestrictedFieldsJson = """["inactiveGroupShouldIgnore"]""",
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = null,
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.RestrictedFields.Should().NotBeNull();
        context
            .RestrictedFields!["crm.opportunities"]
            .Should()
            .BeEquivalentTo(["cost", "secretMargin"]);
        context.RestrictedFields["crm.leads"].Should().BeEquivalentTo(["email"]);
        context.RestrictedFields.Should().NotContainKey("finance.payments");
    }

    [Fact]
    public async Task ResolveAsync_HomeTenantUserGroup_DoesNotLeakGroupRolesWithoutTargetTenantRestrictions()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var homeGroupRoleId = Guid.NewGuid();
        var homeGroupId = Guid.NewGuid();

        db.Tenants.AddRange(
            new Tenant
            {
                Id = homeTenantId,
                Name = "Home",
                Code = "home",
                IsActive = true,
            },
            new Tenant
            {
                Id = targetTenantId,
                Name = "Target",
                Code = "target",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                Username = "cross.group",
                Email = "cross.group@scripe.test",
                PasswordHash = "hash",
                TenantId = homeTenantId,
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.Add(
            new Permission
            {
                Id = permId,
                Resource = "crm.opportunities",
                Action = "view",
                RequiredModule = "CRM",
                IsActive = true,
            }
        );
        db.TenantPermissions.Add(
            new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = targetTenantId,
                PermissionId = permId,
                AssignedBy = adminId,
                AssignedAt = DateTime.UtcNow,
                IsActive = true,
            }
        );
        db.Roles.Add(
            new Role
            {
                Id = homeGroupRoleId,
                NameEn = "Home CRM Manager",
                NameAr = "مدير",
                Code = "HOME_CRM_MANAGER",
                TenantId = homeTenantId,
                IsActive = true,
            }
        );
        db.RolePermissions.Add(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = homeGroupRoleId,
                PermissionId = permId,
                IsActive = true,
            }
        );
        db.UserGroups.Add(
            new UserGroup
            {
                Id = homeGroupId,
                NameEn = "Home Group",
                NameAr = "مجموعة المنزل",
                Code = "HOME_GROUP",
                TenantId = homeTenantId,
                IsActive = true,
            }
        );
        db.AdminUserGroups.Add(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = homeGroupId,
            }
        );
        db.UserGroupRoles.Add(
            new UserGroupRole
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroupId,
                RoleId = homeGroupRoleId,
            }
        );
        db.UserGroupRestrictions.Add(
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroupId,
                PermissionCode = "crm.opportunities.view",
                RestrictedFieldsJson = """["estimatedAmount"]""",
            }
        );
        db.TenantMemberships.Add(
            new TenantMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                MemberTenantId = targetTenantId,
                EffectiveRoleCode = null,
                GrantedAt = DateTime.UtcNow,
                GrantedByAdminId = adminId,
            }
        );
        await db.SaveChangesAsync();

        var resolver = new TenantMembershipContextResolver(db);
        var context = await resolver.ResolveAsync(adminId, targetTenantId);

        context.Should().NotBeNull();
        context!.Roles.Should().NotContain("HOME_CRM_MANAGER");
        context.Permissions.Should().NotContain("crm.opportunities.view");
    }
}
