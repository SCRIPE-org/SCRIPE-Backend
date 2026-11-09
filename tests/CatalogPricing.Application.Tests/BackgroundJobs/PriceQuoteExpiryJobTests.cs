using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.BackgroundJobs;

public sealed class PriceQuoteExpiryJobTests
{
    [Fact]
    public async Task ExecuteAsync_UsesTenantScopedCompareAndSetAndToleratesLostRace()
    {
        var firstTenant = Guid.NewGuid();
        var secondTenant = Guid.NewGuid();
        var firstQuote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = firstTenant,
            QuoteNumber = "Q-1",
        };
        var secondQuote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = secondTenant,
            QuoteNumber = "Q-2",
        };
        var now = new DateTime(2026, 9, 18, 12, 0, 0, DateTimeKind.Utc);
        var quotes = Substitute.For<IPriceQuoteRepository>();
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(now);
        quotes
            .GetDistinctTenantIdsWithExpiredActiveQuotesAsync(now, Arg.Any<CancellationToken>())
            .Returns([firstTenant, secondTenant]);
        quotes
            .GetExpiredActiveQuotesForTenantAsync(firstTenant, now, Arg.Any<CancellationToken>())
            .Returns([firstQuote]);
        quotes
            .GetExpiredActiveQuotesForTenantAsync(secondTenant, now, Arg.Any<CancellationToken>())
            .Returns([secondQuote]);
        quotes
            .TryExpireAsync(firstTenant, firstQuote.Id, now, Arg.Any<CancellationToken>())
            .Returns(0);
        quotes
            .TryExpireAsync(secondTenant, secondQuote.Id, now, Arg.Any<CancellationToken>())
            .Returns(1);

        var job = new PriceQuoteExpiryJob(
            quotes,
            clock,
            Substitute.For<ILogger<PriceQuoteExpiryJob>>()
        );
        await job.ExecuteAsync();

        await quotes
            .Received(1)
            .TryExpireAsync(firstTenant, firstQuote.Id, now, Arg.Any<CancellationToken>());
        await quotes
            .Received(1)
            .TryExpireAsync(secondTenant, secondQuote.Id, now, Arg.Any<CancellationToken>());
        job.CronExpression.Should().Be("0 * * * *");
    }
}
