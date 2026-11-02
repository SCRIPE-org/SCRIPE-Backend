using AwesomeAssertions;
using Core.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Persistence;

public sealed class AdminRepositoryBulkMutationScopeTests
{
    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldExcludeForeignGlobalAndPlatformAccounts()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var roleA = CreateRole(tenantA);
        var roleB = CreateRole(tenantB);
        var globalRoleDefinition = CreateRole(null);
        var inScope = CreateAdmin(tenantA, "in-scope");
        inScope.AdminRoles = [CreateAdminRole(tenantA, roleA.Id)];
        var roleFree = CreateAdmin(tenantA, "role-free");
        roleFree.AdminRoles = [];

        var sharedWithB = CreateAdmin(tenantA, "shared-foreign-role");
        sharedWithB.AdminRoles = [CreateAdminRole(tenantB, roleB.Id)];

        var globalRole = CreateAdmin(tenantA, "global-role");
        globalRole.AdminRoles = [CreateAdminRole(null, globalRoleDefinition.Id)];

        var platformAdmin = CreateAdmin(null, "platform");

        var deletedForeignRole = CreateAdmin(tenantA, "deleted-foreign-role");
        var deletedAssignment = CreateAdminRole(tenantB, roleB.Id);
        deletedAssignment.IsDeleted = true;
        deletedForeignRole.AdminRoles = [deletedAssignment];

        await using var db = IdentityTestDbContextFactory.Create(tenantA);
        db.Tenants.AddRange(
            CreateTenant(tenantA, "tenant-a"),
            CreateTenant(tenantB, "tenant-b")
        );
        db.Admins.AddRange(
            inScope,
            roleFree,
            sharedWithB,
            globalRole,
            platformAdmin,
            deletedForeignRole
        );
        db.Roles.AddRange(roleA, roleB, globalRoleDefinition);
        await db.SaveChangesAsync();

        var repository = new AdminRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Admins, [tenantA])
            .Select(admin => admin.Id)
            .ToListAsync();

        ids.Should().BeEquivalentTo([inScope.Id, roleFree.Id, deletedForeignRole.Id]);
    }

    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldFailClosedForEmptyScope()
    {
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(tenantId, "target");

        await using var db = IdentityTestDbContextFactory.Create(tenantId);
        db.Tenants.Add(CreateTenant(tenantId, "scope-tenant"));
        db.Admins.Add(admin);
        await db.SaveChangesAsync();

        var repository = new AdminRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Admins, [])
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldPreserveAmbientFilterForPlatformScope()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var ownAdmin = CreateAdmin(tenantA, "ambient-own");
        var otherTenantAdmin = CreateAdmin(tenantB, "ambient-other");
        var platformAdmin = CreateAdmin(null, "ambient-platform");

        await using var db = IdentityTestDbContextFactory.Create(tenantA);
        db.Tenants.AddRange(
            CreateTenant(tenantA, "ambient-a"),
            CreateTenant(tenantB, "ambient-b")
        );
        db.Admins.AddRange(ownAdmin, otherTenantAdmin, platformAdmin);
        await db.SaveChangesAsync();

        var repository = new AdminRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Admins, null)
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().BeEquivalentTo([ownAdmin.Id]);
    }

    [Fact]
    public async Task ApplyTenantGuardianProtection_ShouldExcludeProtectedAndLastTenantAdmins()
    {
        var tenantId = Guid.NewGuid();
        var ordinary = CreateAdmin(tenantId, "ordinary");
        var protectedAdmin = CreateAdmin(tenantId, "protected");
        protectedAdmin.IsProtected = true;
        var lastSuperAdmin = CreateAdmin(tenantId, "last-super-admin");
        lastSuperAdmin.IsLastSuperAdminInTenant = true;

        await using var db = IdentityTestDbContextFactory.Create(tenantId);
        db.Tenants.Add(CreateTenant(tenantId, "guardian-tenant"));
        db.Admins.AddRange(ordinary, protectedAdmin, lastSuperAdmin);
        await db.SaveChangesAsync();

        var ids = await AdminRepository
            .ApplyTenantGuardianProtection(db.Admins)
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().ContainSingle().Which.Should().Be(ordinary.Id);
    }

    private static Admin CreateAdmin(Guid? tenantId, string suffix)
    {
        return new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"admin-{suffix}",
            Email = $"{suffix}@example.test",
            PasswordHash = "test-hash",
            AdminRoles = [],
        };
    }

    private static AdminRole CreateAdminRole(Guid? tenantId, Guid roleId)
    {
        return new AdminRole
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            RoleId = roleId,
        };
    }

    private static Role CreateRole(Guid? tenantId)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = $"Role {suffix}",
            NameAr = $"Role AR {suffix}",
            Code = $"role-{suffix}",
        };
    }

    private static Tenant CreateTenant(Guid id, string suffix)
    {
        return new Tenant
        {
            Id = id,
            Name = $"Tenant {suffix}",
            Code = suffix,
        };
    }
}
