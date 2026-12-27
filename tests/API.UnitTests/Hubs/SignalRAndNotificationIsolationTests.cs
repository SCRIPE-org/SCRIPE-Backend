using System.Security.Claims;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Constants;
using Core.Application.DTOs;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace API.UnitTests.Hubs;

/// <summary>
/// Verifies SignalR expiration enforcement on <see cref="NotificationHub"/>, tenant-scoped
/// unread count queries on connect, and encrypted tenant ID enforcement on <see cref="AuditHub"/>.
/// </summary>
public sealed class SignalRAndNotificationIsolationTests
{
    [Fact]
    public void SignalRConfiguration_MapsNotificationHubWithCloseOnAuthenticationExpiration()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSignalRConfiguration();
        using var app = builder.Build();
        app.MapSignalRHubs();

        var notificationEndpoints = ((IEndpointRouteBuilder)app)
            .DataSources.SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e =>
                e.RoutePattern.RawText is not null
                && e.RoutePattern.RawText.StartsWith(
                    "/hubs/notifications",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .ToList();

        notificationEndpoints.Should().NotBeEmpty();
        notificationEndpoints
            .Select(e => e.Metadata.GetMetadata<HttpConnectionDispatcherOptions>())
            .Where(o => o is not null)
            .Should()
            .Contain(o => o!.CloseOnAuthenticationExpiration);
    }

    [Fact]
    public async Task NotificationHub_OnConnected_RequestsUnreadCountScopedToCallerTenantClaim()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var notificationService = Substitute.For<INotificationService>();
        notificationService
            .GetUnreadCountAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(7);

        var caller = Substitute.For<INotificationHubClient>();
        var clients = Substitute.For<IHubCallerClients<INotificationHubClient>>();
        clients.Caller.Returns(caller);
        var groups = Substitute.For<IGroupManager>();

        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("conn-notif-1");
        context.User.Returns(
            new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                        new Claim("operational_user", "true"),
                        new Claim("tenantId", tenantId.ToString()),
                    ],
                    "Bearer"
                )
            )
        );

        var hub = new NotificationHub(
            Substitute.For<ILogger<NotificationHub>>(),
            notificationService
        )
        {
            Clients = clients,
            Groups = groups,
            Context = context,
        };

        await hub.OnConnectedAsync();

        await notificationService
            .Received(1)
            .GetUnreadCountAsync(userId, tenantId, Arg.Any<CancellationToken>());
        await groups
            .Received(1)
            .AddToGroupAsync(
                "conn-notif-1",
                HubGroupNames.ForNotificationUser(tenantId, userId),
                Arg.Any<CancellationToken>()
            );
        await caller.Received(1).UnreadCountUpdated(7);
    }

    [Fact]
    public async Task NotificationHub_ConnectAndDisconnect_IsolatesGroupsByTenantAndUser()
    {
        var userId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var expectedGroupA = HubGroupNames.ForNotificationUser(tenantA, userId);
        var expectedGroupB = HubGroupNames.ForNotificationUser(tenantB, userId);

        expectedGroupA.Should().NotBe(expectedGroupB);
        expectedGroupA.Should().Be($"tenant:{tenantA:D}:user:{userId:D}");

        var notificationService = Substitute.For<INotificationService>();
        var caller = Substitute.For<INotificationHubClient>();
        var clients = Substitute.For<IHubCallerClients<INotificationHubClient>>();
        clients.Caller.Returns(caller);
        var groups = Substitute.For<IGroupManager>();

        var contextItems = new Dictionary<object, object?>();
        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("conn-notif-iso");
        context.Items.Returns(contextItems);
        context.User.Returns(
            new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                        new Claim("operational_user", "true"),
                        new Claim("tenantId", tenantB.ToString()),
                    ],
                    "Bearer"
                )
            )
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(userId);
        currentUser.EffectiveTenantId.Returns(tenantA);

        var hub = new NotificationHub(
            Substitute.For<ILogger<NotificationHub>>(),
            notificationService,
            currentUser
        )
        {
            Clients = clients,
            Groups = groups,
            Context = context,
        };

        await hub.OnConnectedAsync();
        await hub.OnDisconnectedAsync(null);

        await groups
            .Received(1)
            .AddToGroupAsync("conn-notif-iso", expectedGroupA, Arg.Any<CancellationToken>());
        await groups
            .Received(1)
            .RemoveFromGroupAsync("conn-notif-iso", expectedGroupA, Arg.Any<CancellationToken>());
        await groups
            .DidNotReceive()
            .AddToGroupAsync("conn-notif-iso", $"user_{userId}", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotificationHub_CustomerAccountWithSameTenantAndGuidAsUser_IsRejectedBeforeJoiningUserStream()
    {
        var sharedId = Guid.NewGuid();
        var sharedTenantId = Guid.NewGuid();
        var notificationService = Substitute.For<INotificationService>();
        var groups = Substitute.For<IGroupManager>();

        var userContext = CreateNotificationContext(
            "conn-operational-user",
            sharedId,
            sharedTenantId,
            AccountPrincipalTypes.User,
            "true"
        );
        var userHub = new NotificationHub(
            Substitute.For<ILogger<NotificationHub>>(),
            notificationService
        )
        {
            Clients = Substitute.For<IHubCallerClients<INotificationHubClient>>(),
            Groups = groups,
            Context = userContext,
        };

        await userHub.OnConnectedAsync();

        var customerContext = CreateNotificationContext(
            "conn-customer-account",
            sharedId,
            sharedTenantId,
            AccountPrincipalTypes.CustomerAccount,
            "false"
        );
        var customerHub = new NotificationHub(
            Substitute.For<ILogger<NotificationHub>>(),
            notificationService
        )
        {
            Clients = Substitute.For<IHubCallerClients<INotificationHubClient>>(),
            Groups = groups,
            Context = customerContext,
        };

        await customerHub.OnConnectedAsync();
        await customerHub.OnDisconnectedAsync(null);

        await groups
            .Received(1)
            .AddToGroupAsync(
                "conn-operational-user",
                HubGroupNames.ForNotificationUser(sharedTenantId, sharedId),
                Arg.Any<CancellationToken>()
            );
        await groups
            .DidNotReceive()
            .AddToGroupAsync(
                "conn-customer-account",
                HubGroupNames.ForNotificationUser(sharedTenantId, sharedId),
                Arg.Any<CancellationToken>()
            );
        await groups
            .DidNotReceive()
            .RemoveFromGroupAsync(
                "conn-customer-account",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await notificationService
            .Received(1)
            .GetUnreadCountAsync(sharedId, sharedTenantId, Arg.Any<CancellationToken>());
        customerContext.Received(1).Abort();
    }

    [Fact]
    public async Task NotificationHub_RejectsNonSessionCredentialsAndInvalidUserClaims()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var rejectedClaimSets = new[]
        {
            // A personal access token has a real user's claims, but does not represent a session.
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, "fixture"),
                new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                new Claim("operational_user", "true"),
                new Claim("auth_method", "pat"),
                new Claim("pat_id", Guid.NewGuid().ToString()),
                new Claim("tenantId", tenantId.ToString()),
            },
            // API keys pass the general OperationalUserOnly policy but must not get personal stream access.
            new[]
            {
                new Claim("operational_user", "true"),
                new Claim("auth_method", "api_key"),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim("tenantId", tenantId.ToString()),
            },
            new[]
            {
                new Claim("operational_user", "true"),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            },
            new[] { new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User) },
            new[]
            {
                new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.CustomerAccount),
                new Claim("operational_user", "true"),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            },
            new[]
            {
                new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                new Claim("operational_user", "true"),
                new Claim("operational_user", "true"),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            },
            new[]
            {
                new Claim(AccountPrincipalTypes.ClaimName, AccountPrincipalTypes.User),
                new Claim("operational_user", "true"),
                new Claim("tenantId", tenantId.ToString()),
            },
        };

        foreach (var claims in rejectedClaimSets)
        {
            var notificationService = Substitute.For<INotificationService>();
            var groups = Substitute.For<IGroupManager>();
            var context = CreateNotificationContext(
                "conn-rejected",
                new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"))
            );
            var hub = new NotificationHub(
                Substitute.For<ILogger<NotificationHub>>(),
                notificationService
            )
            {
                Clients = Substitute.For<IHubCallerClients<INotificationHubClient>>(),
                Groups = groups,
                Context = context,
            };

            await hub.OnConnectedAsync();
            await hub.OnDisconnectedAsync(null);

            context.Received(1).Abort();
            await groups
                .DidNotReceive()
                .AddToGroupAsync(
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                );
            await groups
                .DidNotReceive()
                .RemoveFromGroupAsync(
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                );
            await notificationService
                .DidNotReceive()
                .GetUnreadCountAsync(
                    Arg.Any<Guid>(),
                    Arg.Any<Guid?>(),
                    Arg.Any<CancellationToken>()
                );
        }
    }

    private static HubCallerContext CreateNotificationContext(
        string connectionId,
        Guid userId,
        Guid tenantId,
        string principalType,
        string userFlag
    ) =>
        CreateNotificationContext(
            connectionId,
            new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(AccountPrincipalTypes.ClaimName, principalType),
                        new Claim("operational_user", userFlag),
                        new Claim("tenantId", tenantId.ToString()),
                    },
                    "Bearer"
                )
            )
        );

    private static HubCallerContext CreateNotificationContext(
        string connectionId,
        ClaimsPrincipal principal
    )
    {
        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns(connectionId);
        context.Items.Returns(new Dictionary<object, object?>());
        context.User.Returns(principal);
        return context;
    }

    [Fact]
    public async Task NotificationService_SendAndUnreadCount_UsesTenantIsolatedGroupAndIdentityResolutionRlsScope()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dbName = Guid.NewGuid().ToString("N");

        var services = new ServiceCollection();
        services.AddDbContext<PostgreSqlIdentityDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddSingleton(new DatabaseOptions { Provider = "PostgreSql", Schema = "identity" });
        services.AddScoped<INotificationDbContext>(sp =>
            sp.GetRequiredService<PostgreSqlIdentityDbContext>()
        );
        var rlsScope = Substitute.For<IRlsElevationScope>();
        rlsScope
            .Begin(Arg.Any<RlsElevationReason>(), Arg.Any<string>())
            .Returns(Substitute.For<IDisposable>());
        services.AddSingleton(rlsScope);

        await using var provider = services.BuildServiceProvider();
        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<PostgreSqlIdentityDbContext>();
            db.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "notif.operator",
                    Email = "notif@scripe.test",
                    PasswordHash = "hash",
                }
            );
            await db.SaveChangesAsync();
        }

        var groupClient = Substitute.For<INotificationHubClient>();
        var hubClients = Substitute.For<IHubClients<INotificationHubClient>>();
        var expectedGroup = HubGroupNames.ForNotificationUser(tenantId, userId);
        hubClients.Group(expectedGroup).Returns(groupClient);
        var hubContext = Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>();
        hubContext.Clients.Returns(hubClients);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc:{ci.ArgAt<Guid>(0):N}");

        var service = new NotificationService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            hubContext,
            idEncryption,
            Substitute.For<ILogger<NotificationService>>()
        );

        await service.SendAsync(
            "Security Notice",
            "Scoped alert",
            NotificationType.Info,
            NotificationTarget.User,
            userId: userId,
            tenantId: tenantId
        );

        hubClients.Received().Group(expectedGroup);
        await groupClient.Received(1).ReceiveNotification(Arg.Any<NotificationPushDto>());
        await groupClient.Received(1).UnreadCountUpdated(1);

        var unread = await service.GetUnreadCountAsync(userId, tenantId, CancellationToken.None);
        unread.Should().Be(1);
        rlsScope
            .Received(1)
            .Begin(RlsElevationReason.IdentityResolution, "NotificationService.GetUnreadCount");
    }

    [Fact]
    public async Task AuditHub_JoinTenantGroup_DecryptsEncryptedTenantIdAndRejectsRawGuidWhenEncryptionPresent()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var encryptedId = "enc-tenant-audit-1";

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(encryptedId).Returns(tenantId);
        idEncryption.TryDecrypt(tenantId.ToString()).Returns((Guid?)null);

        var services = new ServiceCollection().AddSingleton(idEncryption).BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };

        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new TestHttpContextFeature(httpContext));

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.IsOperationalUser.Returns(true);
        user.HasPermission("audit.view").Returns(true);
        user.CanAccessTenant(tenantId).Returns(true);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("audit.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(new[] { tenantId }));

        var groups = Substitute.For<IGroupManager>();
        var hubContext = Substitute.For<IHubContext<AuditHub, IAuditHubClient>>();
        hubContext.Groups.Returns(groups);
        var registry = new AuditHubSubscriptionRegistry(
            hubContext,
            Substitute.For<ILogger<AuditHubSubscriptionRegistry>>()
        );

        var callerContext = Substitute.For<HubCallerContext>();
        callerContext.ConnectionId.Returns("conn-audit-1");
        callerContext.Features.Returns(features);

        var hub = new AuditHub(Substitute.For<ILogger<AuditHub>>(), user, dataScope, registry)
        {
            Groups = groups,
            Context = callerContext,
        };

        await Assert.ThrowsAsync<HubException>(() => hub.JoinTenantGroup(tenantId.ToString()));

        await hub.JoinTenantGroup(encryptedId);

        await groups
            .Received(1)
            .AddToGroupAsync(
                "conn-audit-1",
                HubGroupNames.ForTenant(tenantId),
                Arg.Any<CancellationToken>()
            );
    }

    private sealed class TestHttpContextFeature(HttpContext? httpContext) : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; } = httpContext;
    }
}
