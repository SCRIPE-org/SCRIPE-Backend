using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Persistence;

public sealed class UserRepositoryBulkMutationScopeTests
{
    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldExcludeForeignGlobalAndPlatformAccounts()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var roleA = CreateRole(tenantA);
        var roleB = CreateRole(tenantB);
        var globalRoleDefinition = CreateRole(null);
        var inScope = CreateUser(tenantA, "in-scope");
        inScope.UserRoles = [CreateUserRole(tenantA, roleA.Id)];
        var roleFree = CreateUser(tenantA, "role-free");
        roleFree.UserRoles = [];

        var sharedWithB = CreateUser(tenantA, "shared-foreign-role");
        sharedWithB.UserRoles = [CreateUserRole(tenantB, roleB.Id)];

        var globalRole = CreateUser(tenantA, "global-role");
        globalRole.UserRoles = [CreateUserRole(null, globalRoleDefinition.Id)];

        var platformUser = CreateUser(null, "platform");

        var deletedForeignRole = CreateUser(tenantA, "deleted-foreign-role");
        var deletedAssignment = CreateUserRole(tenantB, roleB.Id);
        deletedAssignment.IsDeleted = true;
        deletedForeignRole.UserRoles = [deletedAssignment];

        await using var db = IdentityTestDbContextFactory.Create(tenantA);
        db.Tenants.AddRange(CreateTenant(tenantA, "tenant-a"), CreateTenant(tenantB, "tenant-b"));
        db.Users.AddRange(
            inScope,
            roleFree,
            sharedWithB,
            globalRole,
            platformUser,
            deletedForeignRole
        );
        db.Roles.AddRange(roleA, roleB, globalRoleDefinition);
        await db.SaveChangesAsync();

        var repository = new UserRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Users, [tenantA])
            .Select(user => user.Id)
            .ToListAsync();

        ids.Should().BeEquivalentTo([inScope.Id, roleFree.Id, deletedForeignRole.Id]);
    }

    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldFailClosedForEmptyScope()
    {
        var tenantId = Guid.NewGuid();
        var user = CreateUser(tenantId, "target");

        await using var db = IdentityTestDbContextFactory.Create(tenantId);
        db.Tenants.Add(CreateTenant(tenantId, "scope-tenant"));
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var repository = new UserRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Users, [])
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyBulkMutationTenantScope_ShouldPreserveAmbientFilterForPlatformScope()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var ownUser = CreateUser(tenantA, "ambient-own");
        var otherTenantUser = CreateUser(tenantB, "ambient-other");
        var platformUser = CreateUser(null, "ambient-platform");

        await using var db = IdentityTestDbContextFactory.Create(tenantA);
        db.Tenants.AddRange(CreateTenant(tenantA, "ambient-a"), CreateTenant(tenantB, "ambient-b"));
        db.Users.AddRange(ownUser, otherTenantUser, platformUser);
        await db.SaveChangesAsync();

        var repository = new UserRepository(db, Substitute.For<ICurrentUser>());
        var ids = await repository
            .ApplyBulkMutationTenantScope(db.Users, null)
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().BeEquivalentTo([ownUser.Id]);
    }

    [Fact]
    public async Task ApplyTenantGuardianProtection_ShouldExcludeProtectedAndLastTenantUsers()
    {
        var tenantId = Guid.NewGuid();
        var ordinary = CreateUser(tenantId, "ordinary");
        var protectedUser = CreateUser(tenantId, "protected");
        protectedUser.IsProtected = true;
        var lastSuperUser = CreateUser(tenantId, "last-super-user");
        lastSuperUser.IsLastSuperUserInTenant = true;

        await using var db = IdentityTestDbContextFactory.Create(tenantId);
        db.Tenants.Add(CreateTenant(tenantId, "guardian-tenant"));
        db.Users.AddRange(ordinary, protectedUser, lastSuperUser);
        await db.SaveChangesAsync();

        var ids = await UserRepository
            .ApplyTenantGuardianProtection(db.Users)
            .Select(candidate => candidate.Id)
            .ToListAsync();

        ids.Should().ContainSingle().Which.Should().Be(ordinary.Id);
    }

    private static global::Identity.Domain.Entities.User CreateUser(Guid? tenantId, string suffix)
    {
        return new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"user-{suffix}",
            Email = $"{suffix}@example.test",
            PasswordHash = "test-hash",
            UserRoles = [],
        };
    }

    private static UserRole CreateUserRole(Guid? tenantId, Guid roleId)
    {
        return new UserRole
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
