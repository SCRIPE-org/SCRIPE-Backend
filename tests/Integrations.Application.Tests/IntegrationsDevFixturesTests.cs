using System.Reflection;
using System.Text.Json;
using API.Controllers;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Features.Webhooks;
using Core.Application.Services;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Venue.Infrastructure.Providers;

namespace Integrations.Application.Tests;

public sealed class IntegrationsDevFixturesTests
{
    [Fact]
    public void WebhookAndHistoryUseRegisteredTenantEventsAndStayOffline()
    {
        var services = new ServiceCollection();
        services.AddEntitlementsApplication();
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();
        var protector = Substitute.For<IWebhookSecretProtector>();
        protector
            .Protect(Arg.Any<string>(), DevSeedConstants.AhlyTenantId)
            .Returns("protected-fixture");
        services.AddSingleton(protector);
        using var provider = services.BuildServiceProvider();
        provider.InitializeWebhookEventCatalogs();

        var fixture = IntegrationsDevDataSeeder.MissingWebhook(false, provider);
        Assert.True(fixture.HasValue);
        var (subscription, delivery) = fixture.Value;
        Assert.False(subscription.IsActive);
        Assert.Equal(WebhookEnvironment.Development, subscription.Environment);
        Assert.EndsWith(".invalid", new Uri(subscription.Url).Host);
        var catalog = WebhookSubscriptionPolicy.ResolveSubscribeAllEvents(
            subscription.TenantId,
            subscription.Scope,
            provider.GetRequiredService<IWebhookEventRegistry>()
        );
        Assert.True(catalog.IsSuccess);
        Assert.NotEmpty(subscription.Events);
        Assert.All(subscription.Events, name => Assert.Contains(name, catalog.Value));
        Assert.Contains(delivery.EventType, subscription.Events);
        Assert.Equal(subscription.Id, delivery.SubscriptionId);
        Assert.Equal(subscription.TenantId, delivery.EventTenantId);
        Assert.Equal(subscription.Url, delivery.RequestUrl);
        using var envelope = JsonDocument.Parse(delivery.PayloadJson);
        var root = envelope.RootElement;
        Assert.Equal(delivery.EventType, root.GetProperty("event").GetString());
        Assert.Equal(delivery.EventDeliveryId, root.GetProperty("deliveryId").GetGuid());
        Assert.Equal(delivery.TenantId, root.GetProperty("tenantId").GetGuid());
        Assert.Equal("paid", root.GetProperty("data").GetProperty("status").GetString());
    }

    [Fact]
    public async Task DemoScopesAndUsageMatchVenuePermissionsAndOwnerTenants()
    {
        var keys = await IntegrationsDevDataSeeder.MissingKeysAsync(
            (_, _) => Task.FromResult(false)
        );
        var owners = new Dictionary<Guid, Guid>
        {
            [DevSeedConstants.AhlyTenantId] = DevSeedConstants.AhlySuperUserId,
            [DevSeedConstants.FalconTenantId] = DevSeedConstants.FalconSuperUserId,
            [DevSeedConstants.ApexTenantId] = DevSeedConstants.ApexSuperUserId,
            [DevSeedConstants.ArabContractorsTenantId] =
                DevSeedConstants.ArabContractorsSuperUserId,
        };
        var permissions = new VenuePermissionProvider()
            .GetPermissions()
            .Where(p => !p.PlatformOnly)
            .Select(p => p.Code)
            .ToHashSet(StringComparer.Ordinal);
        var routePermissions = new Dictionary<string, string>
        {
            ["/api/v1/facilities"] = Permission<FacilitiesController>(
                nameof(FacilitiesController.GetAll)
            ),
            ["/api/v1/reservations"] = Permission<ReservationsController>(
                nameof(ReservationsController.GetReservations)
            ),
        };
        Assert.Equal(owners.Count, keys.Count);
        foreach (var key in keys)
        {
            Assert.Equal(owners[key.TenantId], key.OwnerUserId);
            Assert.Null(key.CreatedBy);
            Assert.Equal(64, key.KeyHash.Length); // Cannot match the 44-character lookup in ApiKeyUsageMiddleware.
            var scopes = key.Scopes.Split(',');
            Assert.All(scopes, code =>
            {
                Assert.Contains(code, permissions);
                Assert.Contains(code, routePermissions.Values);
            });
            var history = IntegrationsDevDataSeeder.KeyHistory(key).ToArray();
            foreach (var log in history.OfType<ApiKeyUsageLog>())
            {
                Assert.Equal(key.Id, log.ApiKeyId);
                Assert.Equal(key.TenantId, log.TenantId);
                Assert.Equal("GET", log.Method);
                Assert.Contains(routePermissions[log.Endpoint], scopes);
            }
            if (key.TenantId == DevSeedConstants.AhlyTenantId)
            {
                var change = Assert.Single(history.OfType<ApiKeyScopeChangeLog>());
                Assert.Equal(key.Scopes, change.NewScopes);
                Assert.Contains(change.PreviousScopes, scopes);
                Assert.Equal(2, history.OfType<ApiKeyUsageLog>().Count());
            }
        }
    }

    [Fact]
    public async Task RepeatedSeedDoesNotAttachHistoryToPreexistingOrUserManagedRecords()
    {
        var all = await IntegrationsDevDataSeeder.MissingKeysAsync(
            (_, _) => Task.FromResult(false)
        );
        var existing = all.Select(key => (key.TenantId, key.Name)).ToHashSet();
        var repeated = await IntegrationsDevDataSeeder.MissingKeysAsync(
            (tenantId, name) => Task.FromResult(existing.Contains((tenantId, name)))
        );
        Assert.Empty(repeated);
        var partial = await IntegrationsDevDataSeeder.MissingKeysAsync(
            (tenantId, _) => Task.FromResult(tenantId == DevSeedConstants.AhlyTenantId)
        );
        Assert.DoesNotContain(partial, key => key.TenantId == DevSeedConstants.AhlyTenantId);
        Assert.Equal(all.Count - 1, partial.Count);
        using var emptyServices = new ServiceCollection().BuildServiceProvider();
        Assert.Null(IntegrationsDevDataSeeder.MissingWebhook(true, emptyServices));
    }

    private static string Permission<T>(string method) =>
        typeof(T).GetMethod(method)!.GetCustomAttribute<PermissionRequiredAttribute>()!.Permission;
}
