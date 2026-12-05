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

/// <summary>
/// Verifies allowlisted server-side sorting, tie-breaking, and unknown-key fallback in
/// <see cref="WorkItemRepository"/>.
/// </summary>
public sealed class WorkItemRepositorySortingTests
{
    [Fact]
    public async Task GetPagedAsync_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerWorkManagementDbContext>()
            .UseInMemoryDatabase($"wm-repo-sort-{Guid.NewGuid():N}")
            .Options;

        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");
        var baseTime = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);

        await using (
            var seedDb = new SqlServerWorkManagementDbContext(
                options,
                new DatabaseOptions(),
                currentUser
            )
        )
        {
            var itemHigh = new WorkItem
            {
                Id = idHigh,
                TenantId = tenantId,
                Title = "Beta Task",
                Status = WorkItemStatus.InProgress,
                Priority = WorkItemPriority.Normal,
                DueAt = baseTime.AddDays(3),
            };
            var itemLow = new WorkItem
            {
                Id = idLow,
                TenantId = tenantId,
                Title = "Alpha Task",
                Status = WorkItemStatus.Todo,
                Priority = WorkItemPriority.Normal,
                DueAt = baseTime.AddDays(2),
            };
            var itemThird = new WorkItem
            {
                Id = idThird,
                TenantId = tenantId,
                Title = "Gamma Task",
                Status = WorkItemStatus.Done,
                Priority = WorkItemPriority.High,
                DueAt = baseTime.AddDays(1),
            };
            seedDb.WorkItems.AddRange(itemHigh, itemLow, itemThird);
            await seedDb.SaveChangesAsync();
            itemHigh.CreatedAt = baseTime.AddHours(1);
            itemLow.CreatedAt = baseTime.AddHours(2);
            itemThird.CreatedAt = baseTime.AddHours(3);
            await seedDb.SaveChangesAsync();
        }

        await using var readDb = new SqlServerWorkManagementDbContext(
            options,
            new DatabaseOptions(),
            currentUser
        );
        var repo = new WorkItemRepository(readDb);

        var (ascTitle, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            CancellationToken.None,
            null,
            "title",
            "asc"
        );
        ascTitle
            .Select(x => x.Title)
            .Should()
            .ContainInOrder("Alpha Task", "Beta Task", "Gamma Task");

        var (descTitle, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            CancellationToken.None,
            null,
            "title",
            "DESC"
        );
        descTitle
            .Select(x => x.Title)
            .Should()
            .ContainInOrder("Gamma Task", "Beta Task", "Alpha Task");

        var (tiePriority, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            CancellationToken.None,
            null,
            "priority",
            "asc"
        );
        tiePriority.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var (fallback, _) = await repo.GetPagedAsync(
            1,
            20,
            null,
            null,
            CancellationToken.None,
            null,
            "invalid_key",
            "asc"
        );
        fallback.Select(x => x.Id).Should().ContainInOrder(idThird, idLow, idHigh);
    }
}
