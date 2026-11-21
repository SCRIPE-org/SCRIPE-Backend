using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;
using WorkManagement.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence.Repositories;

namespace API.UnitTests.WorkManagement;

public sealed class WorkItemRepositoryTests
{
    [Fact]
    public async Task GetPagedAsync_WhenScopedActorIdProvided_FiltersToCreatedByOrAssignedToIdAndPreservesTenantIsolation()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var colleagueId = Guid.NewGuid();
        var dbName = $"wm-repo-own-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerWorkManagementDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var actorUser = Substitute.For<ICurrentUser>();
        actorUser.TenantId.Returns(tenantId);
        actorUser.Id.Returns(actorId);

        var colleagueUser = Substitute.For<ICurrentUser>();
        colleagueUser.TenantId.Returns(tenantId);
        colleagueUser.Id.Returns(colleagueId);

        var otherTenantActor = Substitute.For<ICurrentUser>();
        otherTenantActor.TenantId.Returns(otherTenantId);
        otherTenantActor.Id.Returns(actorId);

        await using (
            var seedActorDb = new SqlServerWorkManagementDbContext(
                options,
                new DatabaseOptions(),
                actorUser
            )
        )
        {
            seedActorDb.WorkItems.Add(
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Title = "Created by actor",
                    Status = WorkItemStatus.Todo,
                    Priority = WorkItemPriority.Normal,
                    AssignedToId = colleagueId,
                }
            );
            await seedActorDb.SaveChangesAsync();
        }

        await using (
            var seedColleagueDb = new SqlServerWorkManagementDbContext(
                options,
                new DatabaseOptions(),
                colleagueUser
            )
        )
        {
            seedColleagueDb.WorkItems.AddRange(
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Title = "Assigned to actor",
                    Status = WorkItemStatus.InProgress,
                    Priority = WorkItemPriority.High,
                    AssignedToId = actorId,
                },
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Title = "Colleague only",
                    Status = WorkItemStatus.Todo,
                    Priority = WorkItemPriority.Critical,
                    AssignedToId = colleagueId,
                }
            );
            await seedColleagueDb.SaveChangesAsync();
        }

        await using (
            var seedOtherTenantDb = new SqlServerWorkManagementDbContext(
                options,
                new DatabaseOptions(),
                otherTenantActor
            )
        )
        {
            seedOtherTenantDb.WorkItems.Add(
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = otherTenantId,
                    Title = "Foreign tenant created by same actor id",
                    Status = WorkItemStatus.Todo,
                    Priority = WorkItemPriority.Critical,
                    AssignedToId = actorId,
                }
            );
            await seedOtherTenantDb.SaveChangesAsync();
        }

        await using var readDb = new SqlServerWorkManagementDbContext(
            options,
            new DatabaseOptions(),
            actorUser
        );
        var repository = new WorkItemRepository(readDb);

        var (ownItems, ownTotal) = await repository.GetPagedAsync(
            page: 1,
            pageSize: 20,
            scopedActorId: actorId
        );

        ownTotal.Should().Be(2);
        ownItems
            .Select(x => x.Title)
            .Should()
            .BeEquivalentTo(["Assigned to actor", "Created by actor"]);

        var (allItems, allTotal) = await repository.GetPagedAsync(page: 1, pageSize: 20);
        allTotal.Should().Be(3);
        allItems.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetPagedAsync_WhenScopedActorIdIsEmptyGuid_FailsClosedWithZeroResults()
    {
        var tenantId = Guid.NewGuid();
        var dbName = $"wm-repo-empty-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerWorkManagementDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(tenantId);
        tenantUser.Id.Returns((Guid?)null);

        await using (
            var seedDb = new SqlServerWorkManagementDbContext(
                options,
                new DatabaseOptions(),
                tenantUser
            )
        )
        {
            seedDb.WorkItems.Add(
                new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Title = "Existing task",
                    Status = WorkItemStatus.Todo,
                    Priority = WorkItemPriority.Normal,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = new SqlServerWorkManagementDbContext(
            options,
            new DatabaseOptions(),
            tenantUser
        );
        var repository = new WorkItemRepository(readDb);

        var (items, total) = await repository.GetPagedAsync(
            page: 1,
            pageSize: 20,
            scopedActorId: Guid.Empty
        );

        total.Should().Be(0);
        items.Should().BeEmpty();
    }
}
