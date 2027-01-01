using Core.Application.Abstractions;
using Core.Application.Services;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Entitlements.Application;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

public sealed class CustomerAccountWebhookSelectorTests
{
    [Fact]
    public async Task RepositoryMatchesExactCustomerKeyAndGlobalWildcardOnly()
    {
        await using var db = CreateDatabase();
        string[] selectors =
        [
            "customer_account.created",
            "*",
            "user.created",
            "user.*",
            "customer_account.*",
            "customer_account.updated",
        ];
        foreach (var selector in selectors)
        {
            db.WebhookSubscriptions.Add(
                new WebhookSubscription
                {
                    Id = Guid.NewGuid(),
                    IsActive = true,
                    Url = "https://example.test/webhook",
                    Events = [selector],
                }
            );
        }
        await db.SaveChangesAsync();
        var repository = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());

        var matches = await repository.GetActiveByEventAsync("customer_account.created", default);

        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, sub => sub.Events.Single() == "*");
        Assert.Contains(matches, sub => sub.Events.Single() == "customer_account.created");
    }

    [Theory]
    [InlineData("created")]
    [InlineData("renewed")]
    [InlineData("cancelled")]
    [InlineData("plan_changed")]
    [InlineData("expired")] // Catalog coverage only. This does not assert an expiry producer.
    public async Task RetainedSelectorsNeedExplicitCutoverBeforeReceivingTheCurrentContract(
        string action
    )
    {
        var historical = $"user_subscription.{action}";
        var current = $"customer_account_subscription.{action}";
        await using var services = new ServiceCollection()
            .AddEntitlementsApplication()
            .BuildServiceProvider();
        var registry = new WebhookEventRegistry();
        services.GetRequiredService<IWebhookEventCatalog>().Register(registry);
        var catalog = registry.GetAll();
        Assert.Contains(catalog, item => item.Key == current);
        Assert.DoesNotContain(catalog, item => item.Key == historical);

        await using var db = CreateDatabase();
        var owner = Guid.NewGuid();
        var retained = Subscription(owner, WebhookScope.TenantOnly, historical);
        var exact = Subscription(owner, WebhookScope.TenantOnly, current);
        var dual = Subscription(owner, WebhookScope.TenantOnly, historical, current);
        var wildcard = Subscription(owner, WebhookScope.TenantOnly, "*");
        var overlap = Subscription(owner, WebhookScope.TenantOnly, historical, "*", current);
        var disabled = Subscription(owner, WebhookScope.TenantOnly, current);
        disabled.IsActive = false;
        var deleted = Subscription(owner, WebhookScope.TenantOnly, current);
        deleted.IsDeleted = true;
        db.WebhookSubscriptions.AddRange(
            retained,
            exact,
            dual,
            wildcard,
            overlap,
            disabled,
            deleted,
            Subscription(owner, WebhookScope.TenantOnly, "user_subscription.*"),
            Subscription(owner, WebhookScope.TenantOnly, "customer_account_subscription.*"),
            Subscription(owner, WebhookScope.TenantOnly, $"customer_account.{action}"),
            Subscription(owner, WebhookScope.TenantOnly, current + ".other")
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new WebhookRepository(db, Substitute.For<ITenantHierarchyService>());

        // Matching cannot stand in for a receiver's payload migration. In particular, created
        // now identifies its subject with customerAccountId. Preserve the historical choice.
        var matches = await repository.GetActiveByEventAsync(current, default);
        Assert.Equal(
            new[] { exact.Id, dual.Id, wildcard.Id, overlap.Id }.Order(),
            matches.Select(sub => sub.Id).Order()
        );
        var original = await repository.GetActiveByEventAsync(historical, default);
        Assert.Equal(
            new[] { retained.Id, dual.Id, wildcard.Id, overlap.Id }.Order(),
            original.Select(sub => sub.Id).Order()
        );
        var stored = await db
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .ToDictionaryAsync(sub => sub.Id);
        Assert.Equal(new[] { historical }, stored[retained.Id].Events);
        Assert.Equal(new[] { historical, current }, stored[dual.Id].Events);
        Assert.Equal(new[] { historical, "*", current }, stored[overlap.Id].Events);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RenewalDispatchHonorsSubjectScopeOncePerEligibleSubscription(bool platform)
    {
        var parent = Guid.NewGuid();
        var child = Guid.NewGuid();
        var sibling = Guid.NewGuid();
        var unavailable = Guid.NewGuid();
        Guid? subject = platform ? null : child;
        var current = new RenewCustomerAccountSubscriptionCommand(
            "subscription",
            "tenant"
        ).WebhookEventType;
        const string historical = "user_subscription.renewed";
        await using var db = CreateDatabase();
        var all = Subscription(null, WebhookScope.AllTenants, current, "*");
        var system = Subscription(null, WebhookScope.PlatformOnly, current);
        var same = Subscription(child, WebhookScope.TenantOnly, historical, current);
        var ancestor = Subscription(parent, WebhookScope.TenantWithChildren, current);
        db.WebhookSubscriptions.AddRange(
            all,
            system,
            same,
            ancestor,
            Subscription(child, WebhookScope.TenantOnly, historical),
            Subscription(null, WebhookScope.AllTenants, historical),
            Subscription(parent, WebhookScope.TenantOnly, current),
            Subscription(sibling, WebhookScope.TenantOnly, historical, current),
            Subscription(sibling, WebhookScope.TenantWithChildren, "*"),
            Subscription(unavailable, WebhookScope.TenantWithChildren, current)
        );
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy.IsDescendantOrSameAsync(parent, child, default).Returns(true);
        hierarchy
            .IsDescendantOrSameAsync(unavailable, child, default)
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("Hierarchy unavailable"))
            );
        var reader = new WebhookRepository(db, hierarchy);
        // Exercise the real selector and hierarchy reads. Substitute only the write side,
        // which uses relational atomic updates unsupported by EF InMemory.
        var repository = Substitute.For<IWebhookRepository>();
        repository
            .GetActiveByEventAsync(Arg.Any<string>(), default)
            .Returns(call => reader.GetActiveByEventAsync(call.Arg<string>(), default));
        repository
            .IsDescendantTenantAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), default)
            .Returns(call =>
                reader.IsDescendantTenantAsync(call.ArgAt<Guid>(0), call.ArgAt<Guid>(1), default)
            );
        await using var services = new ServiceCollection()
            .AddSingleton(repository)
            .AddSingleton(Substitute.For<IUnitOfWork>())
            .BuildServiceProvider();
        var engine = Substitute.For<IWebhookDeliveryEngine>();
        engine
            .DeliverAsync(
                Arg.Any<WebhookSubscription>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                default
            )
            .Returns(_ => new WebhookDeliveryLog { IsSuccess = true, HttpStatusCode = 200 });
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Microsoft.Extensions.Hosting.Environments.Production);
        var service = new WebhookService(
            services.GetRequiredService<IServiceScopeFactory>(),
            engine,
            env,
            NullLogger<WebhookService>.Instance
        );

        // Null exercises platform routing only, without assuming a platform renewal producer.
        await service.DispatchAsync(current, new { tenantId = subject }, subject, default);

        var expected = platform
            ? new[] { all.Id, system.Id }
            : new[] { all.Id, same.Id, ancestor.Id };
        Assert.Equal(expected.Length, engine.ReceivedCalls().Count());
        foreach (var id in expected)
        {
            await engine
                .Received(1)
                .DeliverAsync(
                    Arg.Is<WebhookSubscription>(sub => sub.Id == id),
                    current,
                    Arg.Any<string>(),
                    Arg.Is<Guid>(deliveryId => deliveryId != Guid.Empty),
                    1,
                    subject,
                    default
                );
        }

        if (!platform)
            await hierarchy.Received(1).IsDescendantOrSameAsync(unavailable, child, default);
        else
            Assert.Empty(hierarchy.ReceivedCalls());
    }

    private static PostgreSqlIntegrationsDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlIntegrationsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlIntegrationsDbContext(options, new DatabaseOptions());
    }

    private static WebhookSubscription Subscription(
        Guid? owner,
        WebhookScope scope,
        params string[] selectors
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = owner,
            Scope = scope,
            IsActive = true,
            Url = "https://example.test/webhook",
            Events = selectors,
        };
}
