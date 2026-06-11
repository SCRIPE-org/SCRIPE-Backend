
using Core.Infrastructure.Database;
using FluentAssertions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

public sealed class RoleAndUserGroupRepositoryTests
{
    [Fact]
    public async Task RoleGetExistingIdsAsync_ShouldReturnOnlyDistinctActiveIdsWithoutTracking()
    {
        var roleAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var roleBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedRoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var deletedRole = CreateRole(deletedRoleId, "DELETED");
            deletedRole.IsDeleted = true;

            context.Roles.AddRange(
                CreateRole(roleAId, "ADMIN"),
                CreateRole(roleBId, "EDITOR"),
                deletedRole
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new RoleRepository(context);

            var existingIds = await repository.GetExistingIdsAsync(
                new[]
                {
                    roleAId,
                    Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                    roleAId,
                    roleBId,
                    deletedRoleId,
                }
            );

            existingIds.Should().BeEquivalentTo(new[] { roleAId, roleBId });
            context.ChangeTracker.Entries<Role>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task RoleGetByIdsAsync_ShouldReturnOnlyDistinctActiveRolesWithoutTracking()
    {
        var roleAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var roleBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedRoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var deletedRole = CreateRole(deletedRoleId, "DELETED");
            deletedRole.IsDeleted = true;

            context.Roles.AddRange(
                CreateRole(roleAId, "ADMIN"),
                CreateRole(roleBId, "EDITOR"),
                deletedRole
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new RoleRepository(context);

            var roles = await repository.GetByIdsAsync(
                new[]
                {
                    roleAId,
                    Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                    roleAId,
                    roleBId,
                    deletedRoleId,
                }
            );

            roles.Select(role => role.Id).Should().BeEquivalentTo(new[] { roleAId, roleBId });
            context.ChangeTracker.Entries<Role>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task UserGroupGetExistingIdsAsync_ShouldReturnOnlyDistinctActiveIdsWithoutTracking()
    {
        var groupAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var groupBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedGroupId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var deletedGroup = CreateGroup(deletedGroupId, "DELETED");
            deletedGroup.IsDeleted = true;

            context.UserGroups.AddRange(
                CreateGroup(groupAId, "FINANCE"),
                CreateGroup(groupBId, "SUPPORT"),
                deletedGroup
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new UserGroupRepository(context);

            var existingIds = await repository.GetExistingIdsAsync(
                new[]
                {
                    groupAId,
                    Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                    groupAId,
                    groupBId,
                    deletedGroupId,
                }
            );

            existingIds.Should().BeEquivalentTo(new[] { groupAId, groupBId });
            context.ChangeTracker.Entries<UserGroup>().Should().BeEmpty();
        }
    }

    private static SqlServerIdentityDbContext CreateContext(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(databaseName, databaseRoot)
            .Options;

        return new SqlServerIdentityDbContext(options, CreateDatabaseOptions());
    }

    private static DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = nameof(DatabaseProvider.SqlServer),
            ConnectionString = "Data Source=:memory:",
        };
    }

    private static Role CreateRole(Guid id, string code)
    {
        return new Role
        {
            Id = id,
            Code = code,
            NameEn = code,
            NameAr = code,
            IsDeletable = true,
        };
    }

    private static UserGroup CreateGroup(Guid id, string code)
    {
        return new UserGroup
        {
            Id = id,
            Code = code,
            NameEn = code,
            NameAr = code,
            IsActive = true,
        };
    }
}
