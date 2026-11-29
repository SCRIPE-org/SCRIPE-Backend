using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class RoleAndUserGroupRepositoryTests : BaseIntegrationTest
{
    public RoleAndUserGroupRepositoryTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task RoleGetExistingIdsAsync_ShouldReturnOnlyDistinctActiveIdsWithoutTracking()
    {
        var roleAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var roleBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedRoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

    private PostgreSqlIdentityDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlIdentityDbContext(options, CreateDatabaseOptions());
    }

    private DatabaseOptions CreateDatabaseOptions()
    {
        return new DatabaseOptions
        {
            Provider = "PostgreSql",
            ConnectionString = Factory.ConnectionString,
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
