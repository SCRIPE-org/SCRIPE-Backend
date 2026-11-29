using AstraFlow.Assertions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace API.IntegrationTests.Persistence;

[Collection("DatabaseCollection")]
public sealed class NotificationRepositoryTests : BaseIntegrationTest
{
    public NotificationRepositoryTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task MarkAsReadAsync_ShouldUpdateSingleUnreadNotification()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var targetId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var otherId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        await using (var context = CreateContext())
        {
            context.UserNotifications.AddRange(
                CreateNotification(targetId, userId, isRead: false),
                CreateNotification(otherId, userId, isRead: false)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NotificationRepository(context);

            var updated = await repository.MarkAsReadAsync(targetId, userId);

            updated.Should().BeTrue();
        }

        await using (var context = CreateContext())
        {
            var target = await context.UserNotifications.FindAsync(targetId);
            var other = await context.UserNotifications.FindAsync(otherId);

            target!.IsRead.Should().BeTrue();
            target.ReadAt.Should().NotBeNull();
            other!.IsRead.Should().BeFalse();
            other.ReadAt.Should().BeNull();
        }
    }

    [Fact]
    public async Task MarkAllAsReadAsync_ShouldUpdateOnlyUnreadNotificationsForUser()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var otherUserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        await using (var context = CreateContext())
        {
            context.UserNotifications.AddRange(
                CreateNotification(Guid.NewGuid(), userId, isRead: false),
                CreateNotification(Guid.NewGuid(), userId, isRead: false),
                CreateNotification(Guid.NewGuid(), userId, isRead: true),
                CreateNotification(Guid.NewGuid(), otherUserId, isRead: false)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NotificationRepository(context);

            var updatedCount = await repository.MarkAllAsReadAsync(userId);

            updatedCount.Should().Be(2);
        }

        await using (var context = CreateContext())
        {
            var userNotifications = await context
                .UserNotifications.Where(notification => notification.UserId == userId)
                .ToListAsync();
            var otherUserNotification = await context.UserNotifications.SingleAsync(notification =>
                notification.UserId == otherUserId
            );

            userNotifications.Should().OnlyContain(notification => notification.IsRead);
            userNotifications
                .Where(notification => notification.ReadAt is not null)
                .Should()
                .HaveCount(3);
            otherUserNotification.IsRead.Should().BeFalse();
            otherUserNotification.ReadAt.Should().BeNull();
        }
    }

    [Fact]
    public async Task GetByUserIdAsync_ShouldNotTrackListedNotifications()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        await using (var context = CreateContext())
        {
            context.UserNotifications.Add(
                CreateNotification(Guid.NewGuid(), userId, isRead: false)
            );
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NotificationRepository(context);

            var (items, totalCount) = await repository.GetByUserIdAsync(
                userId,
                page: 1,
                pageSize: 10
            );

            totalCount.Should().Be(1);
            items.Should().ContainSingle();
            context.ChangeTracker.Entries<UserNotification>().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task DeleteAsync_ShouldDeleteOnlyMatchingUserNotification()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var otherUserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var sharedNotificationId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var otherNotificationId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        await using (var context = CreateContext())
        {
            context.UserNotifications.AddRange(
                CreateNotification(sharedNotificationId, userId, isRead: false),
                CreateNotification(otherNotificationId, otherUserId, isRead: false)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NotificationRepository(context);

            var deleted = await repository.DeleteAsync(sharedNotificationId, userId);

            deleted.Should().BeTrue();
        }

        await using (var context = CreateContext())
        {
            var deletedExists = await context.UserNotifications.AnyAsync(notification =>
                notification.Id == sharedNotificationId
            );
            var otherExists = await context.UserNotifications.AnyAsync(notification =>
                notification.Id == otherNotificationId
            );

            deletedExists.Should().BeFalse();
            otherExists.Should().BeTrue();
        }
    }

    [Fact]
    public async Task DeleteAsync_ShouldNotDeleteNotificationForDifferentUser()
    {
        var ownerUserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var requesterUserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var notificationId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        await using (var context = CreateContext())
        {
            context.UserNotifications.Add(
                CreateNotification(notificationId, ownerUserId, isRead: false)
            );

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NotificationRepository(context);

            var deleted = await repository.DeleteAsync(notificationId, requesterUserId);

            deleted.Should().BeFalse();
        }

        await using (var context = CreateContext())
        {
            var notificationExists = await context.UserNotifications.AnyAsync(notification =>
                notification.Id == notificationId
            );

            notificationExists.Should().BeTrue();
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

    private static UserNotification CreateNotification(Guid id, Guid userId, bool isRead)
    {
        return new UserNotification
        {
            Id = id,
            UserId = userId,
            Title = "Test notification",
            Body = "Test notification body",
            Category = NotificationCategory.General,
            IsRead = isRead,
            ReadAt = isRead ? DateTime.UtcNow : null,
        };
    }
}
