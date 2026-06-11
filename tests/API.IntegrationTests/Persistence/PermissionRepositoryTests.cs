
using Core.Infrastructure.Database;
using FluentAssertions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

public sealed class PermissionRepositoryTests
{
    [Fact]
    public async Task GetByIdsAsync_ShouldReturnOnlyDistinctActivePermissionsWithoutTracking()
    {
        var permissionAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var permissionBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedPermissionId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var deletedPermission = CreatePermission(deletedPermissionId, "deleted", "view");
            deletedPermission.IsDeleted = true;

            context.Permissions.AddRange(
                CreatePermission(permissionAId, "roles", "update"),
                CreatePermission(permissionBId, "admins", "view"),
                deletedPermission
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(databaseName, databaseRoot))
        {
            var repository = new PermissionRepository(context);

            var permissions = await repository.GetByIdsAsync(
                new[]
                {
                    permissionAId,
                    Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                    permissionAId,
                    permissionBId,
                    deletedPermissionId,
                }
            );

            permissions.Select(permission => permission.Id)
                .Should()
                .BeEquivalentTo(new[] { permissionAId, permissionBId });
            context.ChangeTracker.Entries<Permission>().Should().BeEmpty();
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

    private static Permission CreatePermission(Guid id, string resource, string action)
    {
        return new Permission
        {
            Id = id,
            Resource = resource,
            Action = action,
            NameEn = $"{resource}.{action}",
            NameAr = $"{resource}.{action}",
            DescriptionEn = $"{resource}.{action}",
            DescriptionAr = $"{resource}.{action}",
        };
    }
}
