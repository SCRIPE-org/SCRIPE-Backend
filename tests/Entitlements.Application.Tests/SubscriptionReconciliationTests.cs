using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Events;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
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
using ISubscriptionPricingService = Entitlements.Application.Abstractions.ISubscriptionPricingService;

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
        var (plan, purchase) = CreatePurchase(tenantId, today);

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

    [Fact]
    public async Task OverlappingExpiryPreservesOtherTenantsGraceProcessingAndInternalAccess()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var publisher = Substitute.For<IPublisher>();
        await using var services = BuildProvider(connection, publisher);
        var cache = services.GetRequiredService<FeatureCache>();
        var commercialId = Guid.NewGuid();
        var internalId = Guid.NewGuid();
        var today = DateTime.UtcNow.Date;
        const string feature = "Integrations.Webhooks.Enabled";

        TenantSubscription Subscription(Guid editionId, SubscriptionStatus status) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.NewGuid(),
                EditionId = editionId,
                Type =
                    status == SubscriptionStatus.Trialing
                        ? SubscriptionType.Trial
                        : SubscriptionType.Monthly,
                Status = status,
                IsActive = status != SubscriptionStatus.Suspended,
                StartDate = today.AddDays(-21),
                TrialEndsAt = status == SubscriptionStatus.Trialing ? today.AddDays(-5) : null,
                EndDate = status == SubscriptionStatus.Active ? today.AddDays(-4) : null,
                GracePeriodEndsAt = today.AddDays(-1),
                ExpiryBehavior = ExpiryBehavior.Suspend,
            };

        var trial = Subscription(commercialId, SubscriptionStatus.Trialing);
        var suspended = Subscription(commercialId, SubscriptionStatus.Suspended);
        var protectedTenant = Subscription(internalId, SubscriptionStatus.Active);
        TenantSubscription[] subscriptions = [trial, suspended, protectedTenant];
        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Editions.AddRange(
                new Edition
                {
                    Id = commercialId,
                    Name = "commercial",
                    DisplayNameEn = "Commercial",
                    Scope = EditionScope.Commercial,
                },
                new Edition
                {
                    Id = internalId,
                    Name = "internal",
                    DisplayNameEn = "Internal",
                    Scope = EditionScope.Internal,
                }
            );
            db.TenantSubscriptions.AddRange(subscriptions);
            await db.SaveChangesAsync();
        }

        // Only the trial overlaps both selectors among the two commercial tenants.
        await using (var control = services.CreateAsyncScope())
        {
            var repository = control.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var due = await repository.GetExpiredSubscriptionsAsync(today);
            due.Count.Should().Be(2);
            due.Select(s => s.Id)
                .ToHashSet()
                .SetEquals([trial.Id, protectedTenant.Id])
                .Should()
                .BeTrue();
            var grace = await repository.GetExpiredGracePeriodsAsync(today);
            grace.Count.Should().Be(3);
            grace
                .Select(s => s.Id)
                .ToHashSet()
                .SetEquals(subscriptions.Select(s => s.Id))
                .Should()
                .BeTrue();
        }

        await using var scope = services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<SubscriptionReconciliationJob>();
        for (var run = 0; run < 2; run++)
        {
            foreach (var subscription in subscriptions)
                cache.Set(subscription.TenantId, new() { [feature] = "true" });

            await job.ExecuteAsync();

            var calls = publisher.ReceivedCalls().ToArray();
            calls.Length.Should().Be(2);
            var events = calls
                .Select(call =>
                {
                    var published = call.GetArguments()[0];
                    published
                        .Should()
                        .BeOfType<DomainEventNotification<SubscriptionExpiredEvent>>();
                    return ((DomainEventNotification<SubscriptionExpiredEvent>)published!).Event;
                })
                .ToArray();

            await using var verify = services.CreateAsyncScope();
            var repository = verify.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            foreach (var expected in subscriptions)
            {
                var history = await repository.GetAllForTenantAsync(expected.TenantId);
                history.Should().ContainSingle();
                var actual = history.Single();
                actual.Id.Should().Be(expected.Id);
                actual.TenantId.Should().Be(expected.TenantId);
                actual.EditionId.Should().Be(expected.EditionId);
                actual.StartDate.Should().Be(expected.StartDate);
                actual.TrialEndsAt.Should().Be(expected.TrialEndsAt);
                actual.GracePeriodEndsAt.Should().Be(expected.GracePeriodEndsAt);
                actual.Type.Should().Be(expected.Type);
                var cached = cache.Get(expected.TenantId);
                if (expected.Id == protectedTenant.Id)
                {
                    actual.Status.Should().Be(SubscriptionStatus.Active);
                    actual.IsActive.Should().BeTrue();
                    actual.EndDate.Should().Be(expected.EndDate);
                    cached![feature].Should().Be("true");
                    continue;
                }

                actual.Status.Should().Be(SubscriptionStatus.Expired);
                actual.IsActive.Should().BeFalse();
                var expiry = events.Single(e => e.TenantId == expected.TenantId);
                expiry.EditionId.Should().Be(commercialId);
                expiry.EditionName.Should().Be("commercial");
                actual.EndDate.Should().Be(expiry.ExpiredAt);
                // The first transition evicts its tenant. Replay must leave a fresh entry alone.
                if (run == 0)
                    cached.Should().BeNull();
                else
                    cached![feature].Should().Be("true");
            }
        }
    }

    [Fact]
    public Task TrialExpiryDeniesFirstWebhookCreationAndRetainsCustomerPurchase() =>
        VerifyWebhookExpiryAsync(overrideOnly: false);

    [Fact]
    public Task TrialExpiryRemovesOnlyTheExpiredTenantsWebhookOverride() =>
        VerifyWebhookExpiryAsync(overrideOnly: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TrialExpiryRejectsWebhookAfterFeatureReadDuringPublication(bool overrideOnly) =>
        VerifyWebhookExpiryAsync(overrideOnly, readDuringPublication: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TrialExpiryFencesFeatureLoadsThatFinishAfterCommit(bool overrideOnly) =>
        VerifyWebhookExpiryAsync(overrideOnly, readDuringPublication: true, delayRead: true);

    private static async Task VerifyWebhookExpiryAsync(
        bool overrideOnly,
        bool readDuringPublication = false,
        bool delayRead = false
    )
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var publisher = Substitute.For<IPublisher>();
        var pause = delayRead ? new ReadPause() : null;
        await using var services = BuildProvider(connection, publisher, pause);
        var tenantId = Guid.NewGuid();
        var today = DateTime.UtcNow.Date;
        var (plan, purchase) = CreatePurchase(tenantId, today);
        var feature = new Feature
        {
            Id = Guid.NewGuid(),
            Name = "Integrations.Webhooks.Enabled",
            Module = "Integrations",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
        };

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = "Operations",
            DisplayNameEn = "Operations",
            Scope = EditionScope.Commercial,
            Features =
            [
                new EditionFeature { Feature = feature, Value = overrideOnly ? "false" : "true" },
            ],
        };

        TenantSubscription Trial(Guid owner) =>
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = owner,
                Edition = edition,
                Type = SubscriptionType.Trial,
                Status = SubscriptionStatus.Trialing,
                StartDate = today.AddDays(-14),
                TrialEndsAt = today.AddDays(2),
                GracePeriodEndsAt = today.AddDays(4),
                ExpiryBehavior = ExpiryBehavior.Suspend,
                IsActive = true,
            };

        TenantFeatureOverride Grant(Guid owner, Guid id) =>
            new()
            {
                Id = id,
                TenantId = owner,
                Feature = feature,
                Value = "true",
                IsActive = true,
            };

        var trial = Trial(tenantId);
        var otherTenant = Guid.NewGuid();
        var grantId = Guid.NewGuid();
        var otherGrantId = Guid.NewGuid();
        var checker = services.GetRequiredService<IFeatureChecker>();
        var cache = services.GetRequiredService<FeatureCache>();

        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.TenantPlans.Add(plan);
            db.CustomerAccountSubscriptions.Add(purchase);
            db.TenantSubscriptions.Add(trial);
            if (overrideOnly)
            {
                db.TenantSubscriptions.Add(Trial(otherTenant));
                db.TenantFeatureOverrides.AddRange(
                    Grant(tenantId, grantId),
                    Grant(otherTenant, otherGrantId)
                );
            }
            await db.SaveChangesAsync();

            (await checker.IsEnabledAsync(tenantId, feature.Name)).Should().BeTrue();
            if (overrideOnly)
                (await checker.IsEnabledAsync(otherTenant, feature.Name)).Should().BeTrue();
            trial.TrialEndsAt = today.AddDays(-3);
            trial.GracePeriodEndsAt = today.AddDays(-1);
            await db.SaveChangesAsync();
        }

        await AssertPurchaseRetainedAsync(connection, purchase);
        await using var scope = services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<SubscriptionReconciliationJob>();
        cache.Get(tenantId)![feature.Name].Should().Be("true");
        Task<bool>? pendingRead = null;
        var otherVersion = cache.CaptureVersion(otherTenant);
        var expiryReads = 0;
        if (readDuringPublication)
        {
            // A reader can refill a tenant entry between invalidation and the outer save.
            publisher
                .Publish(
                    Arg.Is<DomainEventNotification<SubscriptionExpiredEvent>>(n =>
                        n.Event.TenantId == tenantId
                    ),
                    Arg.Any<CancellationToken>()
                )
                .Returns(async _ =>
                {
                    if (pause is null)
                    {
                        await checker.IsEnabledAsync(tenantId, feature.Name);
                    }
                    else
                    {
                        pause.TenantId = tenantId;
                        pendingRead = checker.IsEnabledAsync(tenantId, feature.Name);
                        await pause.Materialized.Task.WaitAsync(TimeSpan.FromSeconds(10));
                    }
                    expiryReads++;
                });
        }

        try
        {
            await job.ExecuteAsync();
        }
        finally
        {
            pause?.Resume.TrySetResult();
            if (pendingRead is not null)
                await pendingRead;
        }
        if (readDuringPublication)
        {
            expiryReads.Should().Be(1);
            cache.CaptureVersion(otherTenant).Should().Be(otherVersion);
            await using var readback = services.CreateAsyncScope();
            var subscriptions =
                readback.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var committed = await subscriptions.GetAllForTenantAsync(tenantId);
            committed.Single().Status.Should().Be(SubscriptionStatus.Expired);
            committed.Single().IsActive.Should().BeFalse();
            await AssertPurchaseRetainedAsync(connection, purchase);
            if (overrideOnly)
                (await checker.IsEnabledAsync(otherTenant, feature.Name)).Should().BeTrue();
        }
        else
        {
            cache.Get(tenantId).Should().BeNull();
        }

        // The protected request must reload the feature itself after final expiry.
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.TenantId.Returns(tenantId);
        user.ClaimTenantId.Returns(tenantId);
        var gate = new FeatureCheckBehavior<
            CreateWebhookSubscriptionCommand,
            Result<WebhookSubscriptionResponse>
        >(checker, user, Substitute.For<ILocalizer>());
        var command = new CreateWebhookSubscriptionCommand(
            "https://fixture.invalid/webhooks",
            null,
            ["customer_account.created"]
        );
        var handlerCalls = 0;
        var result = await gate.Handle(
            command,
            () =>
            {
                handlerCalls++;
                return Task.FromResult(
                    Result.Failure<WebhookSubscriptionResponse>(
                        Error.Validation("Unexpected dispatch.")
                    )
                );
            },
            default
        );
        result.IsFailure.Should().BeTrue();
        handlerCalls.Should().Be(0);
        result.Error.Code.Should().Be("Error.Forbidden");
        // A failed lookup also denies. Require the actual resolved default.
        cache.Get(tenantId)![feature.Name].Should().Be("false");
        await AssertPurchaseRetainedAsync(connection, purchase);

        if (overrideOnly)
        {
            await using var read = services.CreateAsyncScope();
            var overrides = read.ServiceProvider.GetRequiredService<IFeatureOverrideRepository>();
            var expired = await overrides.GetByTenantAndFeatureAsync(
                tenantId,
                feature.Id,
                includeDeleted: true
            );
            expired.Should().NotBeNull();
            expired!.Id.Should().Be(grantId);
            expired.IsDeleted.Should().BeTrue();

            var retained = await overrides.GetByTenantAndFeatureAsync(otherTenant, feature.Id);
            retained.Should().NotBeNull();
            retained!.Id.Should().Be(otherGrantId);
            retained.Value.Should().Be("true");
            // Check both cache isolation and a cold read of the other tenant's grant.
            cache.Get(otherTenant)![feature.Name].Should().Be("true");
            cache.InvalidateTenant(otherTenant);
            (await checker.IsEnabledAsync(otherTenant, feature.Name)).Should().BeTrue();
        }

        await job.ExecuteAsync();
        await using var verify = services.CreateAsyncScope();
        var repository = verify.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var history = await repository.GetAllForTenantAsync(tenantId);
        history.Should().ContainSingle();
        var ended = history.Single();
        ended.Id.Should().Be(trial.Id);
        ended.Status.Should().Be(SubscriptionStatus.Expired);
        ended.IsActive.Should().BeFalse();
        await AssertPurchaseRetainedAsync(connection, purchase);
    }

    private static (TenantPlan Plan, CustomerAccountSubscription Purchase) CreatePurchase(
        Guid tenantId,
        DateTime today
    )
    {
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
        return (plan, purchase);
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
        actual.PaymentMethod.Should().Be(expected.PaymentMethod);
        actual.IsAutoRenew.Should().Be(expected.IsAutoRenew);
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

    [Fact]
    public async Task FallbackFlushEvictsEarlierExpiryBeforePricingFails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var publisher = Substitute.For<IPublisher>();
        var pricing = Substitute.For<ISubscriptionPricingService>();
        await using var services = BuildProvider(connection, publisher, pricing: pricing);
        var cache = services.GetRequiredService<FeatureCache>();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var unaffected = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var fallbackId = Guid.NewGuid();
        var cutoff = DateTime.UtcNow.Date.AddDays(-2);
        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Editions.AddRange(
                new Edition { Id = fallbackId, Name = "base", DisplayNameEn = "Base" },
                new Edition
                {
                    Id = planId,
                    Name = "commercial",
                    DisplayNameEn = "Commercial",
                    Scope = EditionScope.Commercial,
                    FallbackEditionId = fallbackId,
                }
            );
            // Trial in pass one, suspended subscription in pass two. No row order assumption.
            db.TenantSubscriptions.AddRange(
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = first,
                    EditionId = planId,
                    Type = SubscriptionType.Trial,
                    Status = SubscriptionStatus.Trialing,
                    TrialEndsAt = cutoff,
                    StartDate = cutoff.AddDays(-14),
                    GracePeriodEndsAt = cutoff,
                    ExpiryBehavior = ExpiryBehavior.Suspend,
                    IsActive = true,
                },
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = second,
                    EditionId = planId,
                    Type = SubscriptionType.Monthly,
                    Status = SubscriptionStatus.Suspended,
                    StartDate = cutoff.AddDays(-30),
                    GracePeriodEndsAt = cutoff,
                    ExpiryBehavior = ExpiryBehavior.Fallback,
                    IsActive = true,
                }
            );
            await db.SaveChangesAsync();
        }

        const string feature = "Integrations.Webhooks";
        cache.Set(second, new() { [feature] = "true" });
        cache.Set(unaffected, new() { [feature] = "true" });
        var unchanged = cache.CaptureVersion(unaffected);
        var refilled = false;
        publisher
            .Publish(
                Arg.Is<DomainEventNotification<SubscriptionExpiredEvent>>(n =>
                    n.Event.TenantId == first
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                cache.Set(first, new() { [feature] = "true" });
                refilled = true;
                return Task.CompletedTask;
            });
        var invalidatedBeforePricing = false;
        pricing
            .WhenForAnyArgs(p => p.CalculateAsync(default, default, default, default, default))
            .Do(_ =>
            {
                invalidatedBeforePricing =
                    refilled && cache.Get(first) is null && cache.Get(second) is null;
                throw new InvalidOperationException("Simulated pricing failure after the first flush");
            });

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SubscriptionReconciliationJob>().ExecuteAsync();

        invalidatedBeforePricing.Should().BeTrue();
        cache.CaptureVersion(unaffected).Should().Be(unchanged);
        cache.Get(unaffected)![feature].Should().Be("true");
        await using var readback = services.CreateAsyncScope();
        var repo = readback.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        foreach (var tenant in new[] { first, second })
        {
            var saved = (await repo.GetAllForTenantAsync(tenant)).Single();
            saved.Status.Should().Be(SubscriptionStatus.Expired);
            saved.IsActive.Should().BeFalse();
        }
    }

    private sealed class ReadPause
    {
        public Guid? TenantId { get; set; }
        public TaskCompletionSource Materialized { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // The real SQL query has finished before we let reconciliation continue.
    private sealed class PausedReadRepository(EntitlementsDbContext db, ReadPause pause)
        : SubscriptionRepository(db), ISubscriptionRepository
    {
        async Task<IReadOnlyList<TenantSubscription>> ISubscriptionRepository.GetActiveForTenantAsync(
            Guid tenantId,
            CancellationToken ct
        )
        {
            var result = await base.GetActiveForTenantAsync(tenantId, ct);
            if (pause.TenantId == tenantId && pause.Materialized.TrySetResult())
                await pause.Resume.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            return result;
        }
    }

    private static ServiceProvider BuildProvider(
        SqliteConnection connection,
        IPublisher publisher,
        ReadPause? pause = null,
        ISubscriptionPricingService? pricing = null
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddEntitlementsModule(new ConfigurationBuilder().Build());
        services.AddScoped<EntitlementsDbContext>(_ => CreateContext(connection));
        if (pause is not null)
        {
            services.AddSingleton(pause);
            services.AddScoped<ISubscriptionRepository, PausedReadRepository>();
        }
        if (pricing is not null)
            services.AddSingleton(pricing);
        services.AddSingleton(publisher);
        services.AddSingleton(Substitute.For<ITenantHierarchyService>());
        services.AddSingleton(Substitute.For<ICurrencyExchangeService>());
        services.AddSingleton(Substitute.For<IEmailSender>());
        services.AddSingleton(Substitute.For<ITenantUserEmailResolver>());
        services.AddSingleton(Substitute.For<ITenantUrlResolver>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
