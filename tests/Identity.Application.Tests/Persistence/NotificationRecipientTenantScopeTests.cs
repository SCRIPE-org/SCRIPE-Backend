using Core.Application.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// Exercises notification recipient resolution through the real Identity EF model. The
/// in-memory provider verifies LINQ scope behavior only; PostgreSQL translation/runtime remains
/// covered separately by provider acceptance tests.
/// </summary>
public sealed class NotificationRecipientTenantScopeTests
{
    [Fact]
    public async Task GetUserIdsByRoleAsync_RestrictsGlobalRoleRecipientsToRequestedTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var adminA = CreateAdmin(tenantA, "tenant-a");
        var adminB = CreateAdmin(tenantB, "tenant-b");

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(
            CreateTenant(tenantA, "tenant-a"),
            CreateTenant(tenantB, "tenant-b")
        );
        context.Users.AddRange(adminA, adminB);
        context.Roles.Add(
            new Role
            {
                Id = roleId,
                NameEn = "Global Operator",
                NameAr = "مشغل عام",
                Code = "global-operator",
                TenantId = null,
            }
        );
        context.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminA.Id,
                RoleId = roleId,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminB.Id,
                RoleId = roleId,
            }
        );
        await context.SaveChangesAsync();

        var recipients = await context.GetUserIdsByRoleAsync(roleId, tenantA);

        Assert.Equal(new[] { adminA.Id }, recipients);
    }

    [Fact]
    public async Task GetUserIdsByRoleAsync_PlatformScopeDoesNotExpandTenantRoleMembers()
    {
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var platformAdmin = CreateAdmin(null, "platform");
        var tenantAdmin = CreateAdmin(tenantId, "tenant");

        await using var context = IdentityTestDbContextFactory.Create(tenantId: null);
        context.Tenants.Add(CreateTenant(tenantId, "tenant"));
        context.Users.AddRange(platformAdmin, tenantAdmin);
        context.Roles.Add(
            new Role
            {
                Id = roleId,
                NameEn = "Tenant Operator",
                NameAr = "مشغل مستأجر",
                Code = "tenant-operator",
                TenantId = tenantId,
            }
        );
        context.AdminRoles.AddRange(
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = platformAdmin.Id,
                RoleId = roleId,
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                AdminId = tenantAdmin.Id,
                RoleId = roleId,
            }
        );
        await context.SaveChangesAsync();

        var recipients = await context.GetUserIdsByRoleAsync(roleId, tenantId: null);

        Assert.Empty(recipients);
    }

    [Fact]
    public async Task RecipientQueries_EnforceExplicitScopeEvenWhenAmbientFilterDiffers()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminA = CreateAdmin(tenantA, "tenant-a");
        var adminB = CreateAdmin(tenantB, "tenant-b");

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(
            CreateTenant(tenantA, "tenant-a"),
            CreateTenant(tenantB, "tenant-b")
        );
        context.Users.AddRange(adminA, adminB);
        await context.SaveChangesAsync();

        Assert.True(await context.IsRecipientInTenantScopeAsync(adminA.Id, tenantA));
        Assert.False(await context.IsRecipientInTenantScopeAsync(adminB.Id, tenantA));
        Assert.Equal(new[] { adminB.Id }, await context.GetUserIdsByTenantAsync(tenantB));
    }

    [Fact]
    public async Task SendAsync_DoesNotPersistDirectRecipientOutsideTenantScope()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminB = CreateAdmin(tenantB, "tenant-b");

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(
            CreateTenant(tenantA, "tenant-a"),
            CreateTenant(tenantB, "tenant-b")
        );
        context.Users.Add(adminB);
        await context.SaveChangesAsync();

        using var serviceProvider = new ServiceCollection()
            .AddSingleton<INotificationDbContext>(context)
            .BuildServiceProvider();
        var service = CreateNotificationService(
            serviceProvider.GetRequiredService<IServiceScopeFactory>()
        );

        await service.SendAsync(
            "Tenant scoped",
            "Body",
            NotificationType.Info,
            NotificationTarget.User,
            userId: adminB.Id,
            tenantId: tenantA
        );

        Assert.Empty(await context.UserNotifications.ToListAsync());
    }

    [Fact]
    public async Task SendAsync_BroadcastWithTenantScopeOnlyPersistsForThatTenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var adminA = CreateAdmin(tenantA, "tenant-a");
        var adminB = CreateAdmin(tenantB, "tenant-b");

        await using var context = IdentityTestDbContextFactory.Create(tenantA);
        context.Tenants.AddRange(
            CreateTenant(tenantA, "tenant-a"),
            CreateTenant(tenantB, "tenant-b")
        );
        context.Users.AddRange(adminA, adminB);
        await context.SaveChangesAsync();

        using var serviceProvider = new ServiceCollection()
            .AddSingleton<INotificationDbContext>(context)
            .BuildServiceProvider();
        var service = CreateNotificationService(
            serviceProvider.GetRequiredService<IServiceScopeFactory>()
        );

        await service.SendAsync(
            "Tenant broadcast",
            "Body",
            NotificationType.Info,
            NotificationTarget.Broadcast,
            tenantId: tenantA
        );

        var recipientIds = await context
            .UserNotifications.Select(notification => notification.UserId)
            .ToListAsync();
        Assert.Equal(new[] { adminA.Id }, recipientIds);
    }

    private static NotificationService CreateNotificationService(IServiceScopeFactory scopeFactory)
    {
        var clients = Substitute.For<IHubClients<INotificationHubClient>>();
        clients.Group(Arg.Any<string>()).Returns(Substitute.For<INotificationHubClient>());
        var hub = Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>();
        hub.Clients.Returns(clients);

        return new NotificationService(
            scopeFactory,
            hub,
            Substitute.For<IIdEncryptionService>(),
            NullLogger<NotificationService>.Instance
        );
    }

    private static global::Identity.Domain.Entities.User CreateAdmin(Guid? tenantId, string suffix) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = $"admin-{suffix}",
            Email = $"{suffix}@example.test",
            PasswordHash = "test-hash",
            IsActive = true,
        };

    private static Tenant CreateTenant(Guid id, string suffix) =>
        new()
        {
            Id = id,
            Name = $"Tenant {suffix}",
            Code = suffix,
        };
}
