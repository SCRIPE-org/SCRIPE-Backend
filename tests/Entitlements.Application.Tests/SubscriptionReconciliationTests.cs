using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class SubscriptionReconciliationTests
{
    [Fact]
    public async Task SuspendedSubscriptionExpiresOnceAfterGraceAndRetainsEarlierHistory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var publisher = Substitute.For<IPublisher>();
        await using var services = BuildProvider(connection, publisher);
        var tenantId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var earlierId = Guid.NewGuid();
        var suspendedId = Guid.NewGuid();
        var today = DateTime.UtcNow.Date;
        var earlierEnd = today.AddMonths(-2);
        var plan = new TenantPlan
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Standard",
            Status = PlanStatus.Published,
            CurrentVersion = 3,
            AllowMonthly = true,
        };
        var purchase = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerAccountId = Guid.NewGuid(),
            TenantPlanId = plan.Id,
            TenantPlanVersionNumber = plan.CurrentVersion,
            Status = CustomerAccountSubscriptionStatus.Active,
            StartedAt = today.AddDays(-5),
            ExpiresAt = today.AddDays(-5).AddMonths(1),
            OriginalPrice = 50m,
            PaymentMethod = "manual",
            IsAutoRenew = false,
        };

        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.TenantPlans.Add(plan);
            db.CustomerAccountSubscriptions.Add(purchase);
            db.Editions.Add(
                new Edition
                {
                    Id = editionId,
                    Name = "commercial",
                    DisplayNameEn = "Commercial",
                    Scope = EditionScope.Commercial,
                }
            );
            db.TenantSubscriptions.AddRange(
                new TenantSubscription
                {
                    Id = earlierId,
                    TenantId = tenantId,
                    EditionId = editionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Expired,
                    StartDate = earlierEnd.AddMonths(-1),
                    EndDate = earlierEnd,
                    IsActive = false,
                },
                new TenantSubscription
                {
                    Id = suspendedId,
                    TenantId = tenantId,
                    EditionId = editionId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Suspended,
                    StartDate = today.AddMonths(-1),
                    ExpiryBehavior = ExpiryBehavior.Suspend,
                    GracePeriodEndsAt = today.AddDays(2),
                    IsActive = false,
                }
            );
            await db.SaveChangesAsync();
        }

        await using var scope = services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<SubscriptionReconciliationJob>();
        var status = scope.ServiceProvider.GetRequiredService<ISubscriptionStatusProvider>();
        var cache = services.GetRequiredService<FeatureCache>();
        await job.ExecuteAsync();
        var before = await status.GetTenantSubscriptionInfoAsync(tenantId);
        before!.Status.Should().Be(nameof(SubscriptionStatus.Suspended));
        cache.TryGetSubscriptionStatus(tenantId, out _).Should().BeTrue();
        publisher.ReceivedCalls().Should().BeEmpty();
        await AssertPurchaseRetainedAsync(connection, purchase);

        // Move only the cutoff. The job owns the transition and cache invalidation.
        await using (var change = services.CreateAsyncScope())
        {
            var db = change.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var subscriptions =
                change.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var cutoff = today.AddDays(2);
            var justBefore = await subscriptions.GetExpiredGracePeriodsAsync(cutoff.AddTicks(-1));
            justBefore.Should().BeEmpty();
            var due = await subscriptions.GetExpiredGracePeriodsAsync(cutoff);
            due.Should().ContainSingle();
            var row = due.Single();
            row.Id.Should().Be(suspendedId);
            row.TenantId.Should().Be(tenantId);
            row.GracePeriodEndsAt = today.AddDays(-1);
            await db.SaveChangesAsync();
        }

        await job.ExecuteAsync();
        cache.TryGetSubscriptionStatus(tenantId, out _).Should().BeFalse();
        await AssertPurchaseRetainedAsync(connection, purchase);
        await job.ExecuteAsync();
        await AssertPurchaseRetainedAsync(connection, purchase);

        var calls = publisher.ReceivedCalls().ToArray();
        calls.Should().ContainSingle();
        var published = calls.Single().GetArguments()[0];
        published.Should().BeOfType<DomainEventNotification<SubscriptionExpiredEvent>>();
        var expiry = ((DomainEventNotification<SubscriptionExpiredEvent>)published!).Event;
        expiry.TenantId.Should().Be(tenantId);
        expiry.EditionId.Should().Be(editionId);

        await using var verify = services.CreateAsyncScope();
        var repository = verify.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var history = await repository.GetAllForTenantAsync(tenantId);
        history.Count.Should().Be(2);
        var expired = history.Single(s => s.Id == suspendedId);
        expired.Status.Should().Be(SubscriptionStatus.Expired);
        expired.IsActive.Should().BeFalse();
        expired.EndDate.Should().Be(expiry.ExpiredAt);
        var earlier = history.Single(s => s.Id == earlierId);
        earlier.Status.Should().Be(SubscriptionStatus.Expired);
        earlier.StartDate.Should().Be(earlierEnd.AddMonths(-1));
        earlier.EndDate.Should().Be(earlierEnd);
        earlier.EditionId.Should().Be(editionId);
    }

    [Theory]
    [InlineData(SubscriptionStatus.Trialing)]
    [InlineData(SubscriptionStatus.Active)]
    public async Task OverlappingGraceCutoffExpiresOnceWhenFallbackIsRetired(
        SubscriptionStatus status
    )
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var publisher = Substitute.For<IPublisher>();
        await using var services = BuildProvider(connection, publisher);
        var tenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var editionId = Guid.NewGuid();
        var fallbackId = Guid.NewGuid();
        var today = DateTime.UtcNow.Date;
        var cutoff = today.AddDays(-2);
        var graceEnd = today.AddDays(2);

        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Editions.AddRange(
                new Edition
                {
                    Id = fallbackId,
                    Name = "retired",
                    DisplayNameEn = "Retired",
                    IsRetired = true,
                },
                new Edition
                {
                    Id = editionId,
                    Name = "commercial",
                    DisplayNameEn = "Commercial",
                    Scope = EditionScope.Commercial,
                    FallbackEditionId = fallbackId,
                }
            );
            db.TenantSubscriptions.Add(
                new TenantSubscription
                {
                    Id = subscriptionId,
                    TenantId = tenantId,
                    EditionId = editionId,
                    Type =
                        status == SubscriptionStatus.Trialing
                            ? SubscriptionType.Trial
                            : SubscriptionType.Monthly,
                    Status = status,
                    StartDate = cutoff.AddDays(-14),
                    TrialEndsAt = status == SubscriptionStatus.Trialing ? cutoff : null,
                    EndDate = status == SubscriptionStatus.Active ? cutoff : null,
                    GracePeriodEndsAt = graceEnd,
                    ExpiryBehavior = ExpiryBehavior.Fallback,
                    IsActive = true,
                }
            );
            await db.SaveChangesAsync();
        }

        await using var scope = services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<SubscriptionReconciliationJob>();
        await job.ExecuteAsync();
        publisher.ReceivedCalls().Should().BeEmpty();

        await using (var change = services.CreateAsyncScope())
        {
            var subscriptions =
                change.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var before = await subscriptions.GetExpiredSubscriptionsAsync(cutoff.AddTicks(-1));
            before.Should().BeEmpty();
            var due = await subscriptions.GetExpiredSubscriptionsAsync(cutoff);
            due.Should().ContainSingle();
            var subscription = due.Single();
            subscription.Id.Should().Be(subscriptionId);
            subscription.Status.Should().Be(status);
            subscription.IsActive.Should().BeTrue();
            subscription.GracePeriodEndsAt.Should().Be(graceEnd);
            subscription.Edition.FallbackEditionId.Should().Be(fallbackId);
            var editions = change.ServiceProvider.GetRequiredService<IEditionRepository>();
            var fallback = await editions.GetByIdAsync(fallbackId);
            fallback!.IsDeleted.Should().BeFalse();
            fallback.IsRetired.Should().BeTrue();

            subscription.GracePeriodEndsAt = today.AddDays(-1);
            await change
                .ServiceProvider.GetRequiredService<EntitlementsDbContext>()
                .SaveChangesAsync();
        }

        await job.ExecuteAsync();
        var firstPass = publisher.ReceivedCalls().ToArray();
        await job.ExecuteAsync();

        await using var verify = services.CreateAsyncScope();
        var repository = verify.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var history = await repository.GetAllForTenantAsync(tenantId);
        history.Should().ContainSingle();
        var expired = history.Single();
        expired.Id.Should().Be(subscriptionId);
        expired.Status.Should().Be(SubscriptionStatus.Expired);
        expired.IsActive.Should().BeFalse();
        expired.EditionId.Should().Be(editionId);
        expired
            .TrialEndsAt.Should()
            .Be(status == SubscriptionStatus.Trialing ? cutoff : (DateTime?)null);
        publisher.ReceivedCalls().Count().Should().Be(firstPass.Length);
        foreach (var call in firstPass)
        {
            var published = call.GetArguments()[0];
            published.Should().BeOfType<DomainEventNotification<SubscriptionExpiredEvent>>();
            var expiry = ((DomainEventNotification<SubscriptionExpiredEvent>)published!).Event;
            expiry.TenantId.Should().Be(tenantId);
            expiry.EditionId.Should().Be(editionId);
            expired.EndDate.Should().Be(expiry.ExpiredAt);
        }
        firstPass.Length.Should().Be(1);
    }

    private static async Task AssertPurchaseRetainedAsync(
        SqliteConnection connection,
        CustomerAccountSubscription expected
    )
    {
        // The platform job has no caller. Read the purchase as its tenant in a fresh context.
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.TenantId.Returns(expected.TenantId);
        user.EffectiveTenantId.Returns(expected.TenantId);
        await using var db = CreateContext(connection, user);
        var repository = new CustomerAccountSubscriptionRepository(db);
        var purchases = await repository.GetAllForCustomerAccountAsync(
            expected.CustomerAccountId,
            expected.TenantId
        );

        purchases.Should().ContainSingle();
        var actual = purchases.Single();
        actual.Id.Should().Be(expected.Id);
        actual.TenantId.Should().Be(expected.TenantId);
        actual.CustomerAccountId.Should().Be(expected.CustomerAccountId);
        actual.TenantPlanId.Should().Be(expected.TenantPlanId);
        actual.TenantPlan.Id.Should().Be(expected.TenantPlanId);
        actual.TenantPlanVersionNumber.Should().Be(expected.TenantPlanVersionNumber);
        actual.StartedAt.Should().Be(expected.StartedAt);
        actual.ExpiresAt.Should().Be(expected.ExpiresAt);
        actual.OriginalPrice.Should().Be(expected.OriginalPrice);
        actual.Status.Should().Be(CustomerAccountSubscriptionStatus.Active);
        actual.CancelledAt.Should().BeNull();
    }

    private static PostgreSqlEntitlementsDbContext CreateContext(
        SqliteConnection connection,
        ICurrentUser? user = null
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connection)
            .Options;
        return new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            user
        );
    }

    private static ServiceProvider BuildProvider(SqliteConnection connection, IPublisher publisher)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddEntitlementsModule(new ConfigurationBuilder().Build());
        services.AddScoped<EntitlementsDbContext>(_ => CreateContext(connection));
        services.AddSingleton(publisher);
        services.AddSingleton(Substitute.For<ITenantHierarchyService>());
        services.AddSingleton(Substitute.For<ICurrencyExchangeService>());
        services.AddSingleton(Substitute.For<IEmailSender>());
        services.AddSingleton(Substitute.For<ITenantUserEmailResolver>());
        services.AddSingleton(Substitute.For<ITenantUrlResolver>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
