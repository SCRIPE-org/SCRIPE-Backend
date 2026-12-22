using System.Net;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Verifies tenant-safe notification recipient resolution against the explicitly approved local
/// PostgreSQL scratch database. Only synthetic rows with unique IDs are inserted and removed.
/// </summary>
public sealed class NotificationRecipientPostgreSqlAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_IDENTITY_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_ALLMODULES_20261023_TEST";

    [IdentityPostgreSqlFact]
    public async Task SendAsync_EnforcesTenantScopeForDirectRoleAndBroadcastRecipients()
    {
        var connectionString = RequireApprovedConnection();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var adminA = CreateAdmin(tenantA, "tenant-a");
        var adminB = CreateAdmin(tenantB, "tenant-b");
        var assignmentA = new UserRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminA.Id,
            RoleId = roleId,
        };
        var assignmentB = new UserRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminB.Id,
            RoleId = roleId,
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantA);
        currentUser.EffectiveTenantId.Returns(tenantA);

        try
        {
            await using (var setup = CreateContext(connectionString, currentUser))
            {
                await setup.Database.MigrateAsync();
                setup.Tenants.AddRange(
                    CreateTenant(tenantA, "tenant-a"),
                    CreateTenant(tenantB, "tenant-b")
                );
                setup.Users.AddRange(adminA, adminB);
                setup.Roles.Add(
                    new Role
                    {
                        Id = roleId,
                        NameEn = $"Global role {roleId:N}",
                        NameAr = "دور عام",
                        Code = $"global-role-{roleId:N}",
                    }
                );
                setup.AdminRoles.AddRange(assignmentA, assignmentB);
                await setup.SaveChangesAsync();
            }

            await using (var context = CreateContext(connectionString, currentUser))
            {
                var hubClients = Substitute.For<IHubClients<INotificationHubClient>>();
                hubClients
                    .Group(Arg.Any<string>())
                    .Returns(Substitute.For<INotificationHubClient>());
                var hub = Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>();
                hub.Clients.Returns(hubClients);
                using var services = new ServiceCollection()
                    .AddSingleton<INotificationDbContext>(context)
                    .BuildServiceProvider();
                var notificationService = new NotificationService(
                    services.GetRequiredService<IServiceScopeFactory>(),
                    hub,
                    Substitute.For<IIdEncryptionService>(),
                    NullLogger<NotificationService>.Instance
                );

                await notificationService.SendAsync(
                    "Direct recipient scope",
                    "Synthetic test",
                    NotificationType.Info,
                    NotificationTarget.User,
                    userId: adminA.Id,
                    tenantId: tenantA
                );
                await notificationService.SendAsync(
                    "Direct recipient scope",
                    "Synthetic test",
                    NotificationType.Info,
                    NotificationTarget.User,
                    userId: adminB.Id,
                    tenantId: tenantA
                );
                await notificationService.SendAsync(
                    "Role recipient scope",
                    "Synthetic test",
                    NotificationType.Info,
                    NotificationTarget.Role,
                    userId: roleId,
                    tenantId: tenantA
                );
                await notificationService.SendAsync(
                    "Broadcast recipient scope",
                    "Synthetic test",
                    NotificationType.Info,
                    NotificationTarget.Broadcast,
                    tenantId: tenantA
                );

                var persisted = await context
                    .UserNotifications.AsNoTracking()
                    .Where(notification =>
                        notification.UserId == adminA.Id || notification.UserId == adminB.Id
                    )
                    .Where(notification =>
                        notification.Title == "Role recipient scope"
                        || notification.Title == "Broadcast recipient scope"
                        || notification.Title == "Direct recipient scope"
                    )
                    .ToListAsync();

                Assert.Equal(3, persisted.Count);
                Assert.All(persisted, notification => Assert.Equal(adminA.Id, notification.UserId));
                Assert.DoesNotContain(persisted, notification => notification.UserId == adminB.Id);
            }
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, currentUser);
            await cleanup
                .UserNotifications.IgnoreQueryFilters()
                .Where(notification =>
                    notification.UserId == adminA.Id || notification.UserId == adminB.Id
                )
                .Where(notification =>
                    notification.Title == "Role recipient scope"
                    || notification.Title == "Broadcast recipient scope"
                    || notification.Title == "Direct recipient scope"
                )
                .ExecuteDeleteAsync();
            await cleanup
                .AdminRoles.IgnoreQueryFilters()
                .Where(assignment =>
                    assignment.Id == assignmentA.Id || assignment.Id == assignmentB.Id
                )
                .ExecuteDeleteAsync();
            await cleanup
                .Users.IgnoreQueryFilters()
                .Where(admin => admin.Id == adminA.Id || admin.Id == adminB.Id)
                .ExecuteDeleteAsync();
            await cleanup
                .Roles.IgnoreQueryFilters()
                .Where(role => role.Id == roleId)
                .ExecuteDeleteAsync();
            await cleanup
                .Tenants.IgnoreQueryFilters()
                .Where(tenant => tenant.Id == tenantA || tenant.Id == tenantB)
                .ExecuteDeleteAsync();
        }
    }

    private static PostgreSqlIdentityDbContext CreateContext(
        string connectionString,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new PostgreSqlIdentityDbContext(
            options,
            new DatabaseOptions
            {
                Mode = "Single",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved loopback PostgreSQL scratch database."
            );
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(parsed.Host, out var address) && IPAddress.IsLoopback(address));
        if (
            !isLoopback
            || !string.Equals(parsed.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Notification recipient acceptance requires the exact approved loopback scratch database."
            );
        }

        return connectionString;
    }

    private static global::Identity.Domain.Entities.User CreateAdmin(Guid tenantId, string suffix) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"sf-notify-{suffix}-{Guid.NewGuid():N}",
            Email = $"sf-notify-{suffix}-{Guid.NewGuid():N}@example.test",
            PasswordHash = "synthetic-test-hash",
            IsActive = true,
        };

    private static Tenant CreateTenant(Guid id, string suffix) =>
        new()
        {
            Id = id,
            Name = $"Synthetic notification tenant {suffix}",
            Code = $"SFNOTIFY{id:N}",
            HierarchyPath = $"/{id}/",
            HierarchyLevel = 0,
        };
}
