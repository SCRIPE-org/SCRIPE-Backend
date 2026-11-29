using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Services;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class PriceSnapshotCaptureServiceTests
{
    [Fact]
    public async Task CapturePending_NormalizesKeyAndConflictsWhenReplayIntentChanges()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var startUtc = DateTime.UtcNow.AddDays(1);
        var endUtc = startUtc.AddHours(1);
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        snapshots
            .GetByCaptureIdempotencyKeyAsync(tenantId, "capture-key", Arg.Any<CancellationToken>())
            .Returns(
                new PriceSnapshot
                {
                    TenantId = tenantId,
                    PriceQuoteId = quoteId,
                    ReservationId = reservationId,
                    ResourceId = resourceId,
                    PayerPartyId = Guid.NewGuid(),
                    Quantity = 1,
                    RequestedStartUtc = startUtc,
                    RequestedEndUtc = endUtc,
                }
            );

        var service = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>()
        );

        var result = await service.CapturePendingAsync(
            new PriceSnapshotCaptureRequest(
                tenantId,
                quoteId,
                reservationId,
                resourceId,
                payerId,
                1,
                startUtc,
                endUtc,
                "  capture-key  ",
                null
            )
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.OperationConflict, result.Error.Code);
        await snapshots
            .Received(1)
            .GetByCaptureIdempotencyKeyAsync(tenantId, "capture-key", Arg.Any<CancellationToken>());
    }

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
            Substitute.For<ILogger<PriceSnapshotCaptureService>>()
        );

        var result = await service.MarkBoundAsync(
            tenantId,
            snapshot.Id,
            reservationId,
            Guid.NewGuid(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        snapshot.Status.Should().Be(PriceSnapshotStatus.Bound);
        quote.Status.Should().Be(PriceQuoteStatus.Converted);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
