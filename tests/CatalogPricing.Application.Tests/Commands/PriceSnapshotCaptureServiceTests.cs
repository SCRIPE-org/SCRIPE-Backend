using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Services;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class PriceSnapshotCaptureServiceTests
{
    [Fact]
    public async Task MarkBound_AdvancesSnapshotAndQuoteTogetherOnlyAfterRsbConfirmation()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var snapshot = new PriceSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PriceQuoteId = quoteId,
            ReservationId = reservationId,
            Status = PriceSnapshotStatus.PendingBinding,
        };
        var quote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            QuoteNumber = "QTE-1",
            Status = PriceQuoteStatus.Active,
        };
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        var quotes = Substitute.For<IPriceQuoteRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        snapshots.GetByIdAsync(snapshot.Id, Arg.Any<CancellationToken>()).Returns(snapshot);
        quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quote);

        var service = new PriceSnapshotCaptureService(
            quotes,
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            unitOfWork,
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>());

        var result = await service.MarkBoundAsync(tenantId, snapshot.Id, reservationId, Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        snapshot.Status.Should().Be(PriceSnapshotStatus.Bound);
        quote.Status.Should().Be(PriceQuoteStatus.Converted);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
