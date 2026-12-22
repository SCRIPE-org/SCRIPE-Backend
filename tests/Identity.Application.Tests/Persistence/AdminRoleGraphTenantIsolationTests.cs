using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Verifies <see cref="AdminRepository.GetWithRolesAsync"/> enforces strict tenant isolation on
/// <see cref="AdminUserGroup"/> role inheritance and <see cref="UserGroupRestriction"/> caps so
/// foreign-tenant groups never leak roles or restrictions into an administrator's home graph.
/// </summary>
public sealed class AdminRoleGraphTenantIsolationTests
{
    [Fact]
    public async Task GetWithRolesAsync_ExcludesForeignTenantUserGroupRolesAndRestrictions_WhilePreservingHomeAndGlobalGroups()
    {
        var adminId = Guid.NewGuid();
        var homeTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        var permLeads = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
            RequiredModule = "CRM",
            IsActive = true,
        };
        var permTickets = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "tickets",
            Action = "view",
            RequiredModule = "Support",
            IsActive = true,
        };
        var permOpp = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.opportunities",
            Action = "manage",
            RequiredModule = "CRM",
            IsActive = true,
        };

        var homeRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "HOME_REP",
            NameEn = "Home Rep",
            NameAr = "مندوب",
            TenantId = homeTenantId,
            Priority = 10,
            IsActive = true,
        };
        var globalRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "GLOBAL_SUPPORT",
            NameEn = "Global Support",
            NameAr = "دعم عام",
            TenantId = null,
            Priority = 20,
            IsActive = true,
        };
        var foreignRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "FOREIGN_MANAGER",
            NameEn = "Foreign Manager",
            NameAr = "مدير أجنبي",
            TenantId = foreignTenantId,
            Priority = 5,
            IsActive = true,
        };

        var homeGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            Code = "HOME_GRP",
            NameEn = "Home Group",
            NameAr = "مجموعة محلية",
            TenantId = homeTenantId,
            IsActive = true,
        };
        var globalGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            Code = "GLOBAL_GRP",
            NameEn = "Global Group",
            NameAr = "مجموعة عامة",
            TenantId = null,
            IsActive = true,
        };
        var foreignGroup = new UserGroup
        {
            Id = Guid.NewGuid(),
            Code = "FOREIGN_GRP",
            NameEn = "Foreign Group",
            NameAr = "مجموعة أجنبية",
            TenantId = foreignTenantId,
            IsActive = true,
        };

        await using var db = IdentityTestDbContextFactory.Create(null);
        db.Tenants.AddRange(
            new Tenant
            {
                Id = homeTenantId,
                Name = "Home Club",
                Code = "HOME",
                IsActive = true,
            },
            new Tenant
            {
                Id = foreignTenantId,
                Name = "Foreign Club",
                Code = "FOREIGN",
                IsActive = true,
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = adminId,
                TenantId = homeTenantId,
                Username = "home.admin",
                Email = "home.admin@scripe.test",
                PasswordHash = "test-hash",
                IsActive = true,
                IsAccountActivated = true,
            }
        );
        db.Permissions.AddRange(permLeads, permTickets, permOpp);
        db.Roles.AddRange(homeRole, globalRole, foreignRole);
        db.RolePermissions.AddRange(
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = homeRole.Id,
                PermissionId = permLeads.Id,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = globalRole.Id,
                PermissionId = permTickets.Id,
                IsActive = true,
            },
            new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = foreignRole.Id,
                PermissionId = permOpp.Id,
                IsActive = true,
            }
        );
        db.UserGroups.AddRange(homeGroup, globalGroup, foreignGroup);
        db.UserGroupRoles.AddRange(
            new UserGroupRole
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroup.Id,
                RoleId = homeRole.Id,
            },
            new UserGroupRole
            {
                Id = Guid.NewGuid(),
                UserGroupId = globalGroup.Id,
                RoleId = globalRole.Id,
            },
            new UserGroupRole
            {
                Id = Guid.NewGuid(),
                UserGroupId = foreignGroup.Id,
                RoleId = foreignRole.Id,
            }
        );
        db.UserGroupRestrictions.AddRange(
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = homeGroup.Id,
                PermissionCode = "crm.leads.view",
                RestrictedFieldsJson = """["email"]""",
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = globalGroup.Id,
                PermissionCode = "tickets.view",
                RestrictedFieldsJson = """["internalNotes"]""",
            },
            new UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = foreignGroup.Id,
                PermissionCode = "crm.opportunities.manage",
                RestrictedFieldsJson = """["margin"]""",
            }
        );
        db.AdminUserGroups.AddRange(
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = homeGroup.Id,
            },
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = globalGroup.Id,
            },
            new UserGroupMembership
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                UserGroupId = foreignGroup.Id,
            }
        );
        await db.SaveChangesAsync();

        var repository = new UserRepository(db, Substitute.For<ICurrentUser>());
        var loaded = await repository.GetWithRolesAsync(adminId);

        loaded.Should().NotBeNull();
        loaded!
            .AdminRoles.Select(ar => ar.Role.Code)
            .Should()
            .BeEquivalentTo(["HOME_REP", "GLOBAL_SUPPORT"]);
        loaded.AdminRoles.Select(ar => ar.Role.Code).Should().NotContain("FOREIGN_MANAGER");

        loaded
            .GroupRestrictions.Select(gr => gr.PermissionCode)
            .Should()
            .BeEquivalentTo(["crm.leads.view", "tickets.view"]);
        loaded
            .GroupRestrictions.Select(gr => gr.PermissionCode)
            .Should()
            .NotContain("crm.opportunities.manage");
    }
}
