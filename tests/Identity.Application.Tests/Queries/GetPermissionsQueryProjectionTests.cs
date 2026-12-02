using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Permission;
using Identity.Application.Projections;
using Identity.Application.Queries.Permission;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Queries;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Queries;

public sealed class GetPermissionsQueryProjectionTests
{
    [Fact]
    public async Task Handle_FiltersProjectsAndEncryptsPermissionIdentifiers()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var dbOptions = new DbContextOptionsBuilder<PermissionProjectionDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new PermissionProjectionDbContext(dbOptions);
        await dbContext.Database.EnsureCreatedAsync();

        var matchingId = Guid.NewGuid();
        dbContext.Permissions.AddRange(
            new Permission
            {
                Id = matchingId,
                Resource = "menus",
                Action = "view",
                Category = "identity",
                DescriptionEn = "View menu access",
                NameEn = "Menu access",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "menus",
                Action = "edit",
                Category = "billing",
                DescriptionEn = "Edit menu access",
            },
            new Permission
            {
                Id = Guid.NewGuid(),
                Resource = "venues",
                Action = "view",
                Category = "identity",
                DescriptionEn = "View venue access",
            }
        );
        await dbContext.SaveChangesAsync();

        var repository = Substitute.For<IPermissionRepository>();
        repository.AsNoTracking().Returns(dbContext.Permissions.AsNoTracking());

        var projections = Substitute.For<IProjectionRegistry>();
        projections
            .Get<Permission, PermissionResponse>()
            .Returns(new PermissionResponseProjection());

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted:{call.Arg<Guid>()}");

        var hostUser = Substitute.For<ICurrentUser>();
        hostUser.IsAuthenticated.Returns(true);
        hostUser.TenantId.Returns((Guid?)null);
        hostUser.EffectiveTenantId.Returns((Guid?)null);
        hostUser.IsMembershipContext.Returns(false);

        var handler = new GetPermissionsQueryHandler(
            new PermissionListProjectionQuery(repository, projections),
            idEncryption,
            hostUser
        );

        var result = await handler.Handle(
            new GetPermissionsQuery(Category: "IDENTITY", Search: "MENU"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        var permission = Assert.Single(result.Value);
        Assert.Equal($"encrypted:{matchingId}", permission.Id);
        Assert.Equal("menus", permission.Resource);
        Assert.Equal("view", permission.Action);
        Assert.Equal("menus.view", permission.Code);
        Assert.Equal("Menu access", permission.NameEn);
    }

    private sealed class PermissionProjectionDbContext(
        DbContextOptions<PermissionProjectionDbContext> options
    ) : DbContext(options)
    {
        public DbSet<Permission> Permissions => Set<Permission>();
    }
}
