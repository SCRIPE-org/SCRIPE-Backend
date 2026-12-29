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

        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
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
        await job.ExecuteAsync();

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

    private static ServiceProvider BuildProvider(SqliteConnection connection, IPublisher publisher)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
            .UseSqlite(connection)
            .Options;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddEntitlementsModule(new ConfigurationBuilder().Build());
        services.AddScoped<EntitlementsDbContext>(_ => new PostgreSqlEntitlementsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            null
        ));
        services.AddSingleton(publisher);
        services.AddSingleton(Substitute.For<ITenantHierarchyService>());
        services.AddSingleton(Substitute.For<ICurrencyExchangeService>());
        services.AddSingleton(Substitute.For<IEmailSender>());
        services.AddSingleton(Substitute.For<ITenantUserEmailResolver>());
        services.AddSingleton(Substitute.For<ITenantUrlResolver>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
