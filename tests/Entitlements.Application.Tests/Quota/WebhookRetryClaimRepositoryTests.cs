using AstraFlow.Assertions;
using Entitlements.Domain.Entities;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Tests.Quota;

public sealed class WebhookRetryClaimRepositoryTests
{
    [Fact]
    public async Task PaymobRetryClaim_SecondDeliveryCannotClaimProcessingEvent()
    {
        await using var database = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var eventId = $"paymob:{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;

        await using (var seed = database.CreateContext(tenantId))
        {
            seed.PaymobEventLogs.Add(
                new PaymobEventLog
                {
                    Id = Guid.NewGuid(),
                    PaymobEventId = eventId,
                    EventType = "paymob.transaction.success",
                    Status = "Failed",
                    AttemptCount = 1,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await seed.SaveChangesAsync();
        }

        bool firstClaim;
        await using (var first = database.CreateContext(tenantId))
        {
            firstClaim = await new PaymobEventLogRepository(first).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                "{\"eventType\":\"safe\"}",
                now
            );
        }

        bool secondClaim;
        await using (var second = database.CreateContext(tenantId))
        {
            secondClaim = await new PaymobEventLogRepository(second).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                "{\"eventType\":\"safe\"}",
                now.AddSeconds(1)
            );
        }

        firstClaim.Should().BeTrue();
        secondClaim.Should().BeFalse();

        await using var verify = database.CreateContext(tenantId);
        var persisted = await verify.PaymobEventLogs.AsNoTracking().SingleAsync();
        persisted.Should().NotBeNull();
        persisted!.Status.Should().Be("Processing");
        persisted.AttemptCount.Should().Be(2);
        persisted.SafeMetadataJson.Should().Be("{\"eventType\":\"safe\"}");
        persisted.ProcessedAt.Should().Be(now);
    }

    [Fact]
    public async Task StripeRetryClaim_SecondDeliveryCannotClaimProcessingEvent()
    {
        await using var database = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var eventId = $"evt_{Guid.NewGuid():N}";
        var now = DateTime.UtcNow;

        await using (var seed = database.CreateContext(tenantId))
        {
            seed.StripeEventLogs.Add(
                new StripeEventLog
                {
                    Id = Guid.NewGuid(),
                    StripeEventId = eventId,
                    EventType = "checkout.session.completed",
                    Status = "RecoveryPending",
                    AttemptCount = 3,
                    SafeMetadataJson = "{}",
                    ProcessedAt = now.AddMinutes(-1),
                }
            );
            await seed.SaveChangesAsync();
        }

        bool firstClaim;
        await using (var first = database.CreateContext(tenantId))
        {
            firstClaim = await new StripeEventLogRepository(first).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                "{\"eventType\":\"safe\"}",
                now
            );
        }

        bool secondClaim;
        await using (var second = database.CreateContext(tenantId))
        {
            secondClaim = await new StripeEventLogRepository(second).TryClaimForRetryAsync(
                eventId,
                now.AddMinutes(-5),
                "{\"eventType\":\"safe\"}",
                now.AddSeconds(1)
            );
        }

        firstClaim.Should().BeTrue();
        secondClaim.Should().BeFalse();

        await using var verify = database.CreateContext(tenantId);
        var persisted = await verify.StripeEventLogs.AsNoTracking().SingleAsync();
        persisted.Status.Should().Be("Processing");
        persisted.AttemptCount.Should().Be(4);
        persisted.SafeMetadataJson.Should().Be("{\"eventType\":\"safe\"}");
        persisted.ProcessedAt.Should().Be(now);
    }
}
