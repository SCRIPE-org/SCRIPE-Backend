using System.Security.Claims;
using API.Extensions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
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
        await caller.Received(1).UnreadCountUpdated(7);
    }

    [Fact]
    public async Task AuditHub_JoinTenantGroup_DecryptsEncryptedTenantIdAndRejectsRawGuidWhenEncryptionPresent()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var encryptedId = "enc-tenant-audit-1";

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(encryptedId).Returns(tenantId);
        idEncryption.TryDecrypt(tenantId.ToString()).Returns((Guid?)null);

        var services = new ServiceCollection()
            .AddSingleton(idEncryption)
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };

        var features = new FeatureCollection();
        features.Set<IHttpContextFeature>(new TestHttpContextFeature(httpContext));

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(adminId);
        user.IsAdmin.Returns(true);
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

        var hub = new AuditHub(
            Substitute.For<ILogger<AuditHub>>(),
            user,
            dataScope,
            registry
        )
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
