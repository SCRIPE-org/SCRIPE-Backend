using AstraFlow.Assertions;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class PermissionRepositoryTests : BaseIntegrationTest
{
    public PermissionRepositoryTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task GetByIdsAsync_ShouldReturnOnlyDistinctActivePermissionsWithoutTracking()
    {
        var permissionAId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var permissionBId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var deletedPermissionId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        await using (var context = CreateContext())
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

        await using (var context = CreateContext())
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

            permissions
                .Select(permission => permission.Id)
                .Should()
                .BeEquivalentTo(new[] { permissionAId, permissionBId });
            context.ChangeTracker.Entries<Permission>().Should().BeEmpty();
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
